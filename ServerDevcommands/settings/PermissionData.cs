using System;
using System.Collections.Generic;
using System.Linq;
using Service;

namespace ServerDevcommands;

public class PermissionData
{
  // Might not be strictly needed but good that there is something to separate peer entries from group entries.
  private const string AnyCharacter = "*";
  private const string SteamPrefix = "Steam_";
  private readonly List<PermissionEntry> _entries;
  private readonly Dictionary<string, PermissionEntry> _entriesByKey;
  private readonly Dictionary<string, HashSet<string>> _groupsCache;
  private readonly Dictionary<string, bool?> _adminOverrideCache;

  public static string ShortId(string hostname) => hostname.StartsWith(SteamPrefix, StringComparison.Ordinal) ? hostname.Substring(SteamPrefix.Length) : hostname;

  public static string FullId(string hostname) => hostname.Contains("_") ? hostname : SteamPrefix + hostname;

  public static string PeerKey(string hostname, string characterId)
  {
    if (string.IsNullOrWhiteSpace(hostname) || string.IsNullOrWhiteSpace(characterId))
      return "";
    return $"{ShortId(hostname)}_{characterId}";
  }

  public static string PeerWildcardKey(string hostname)
  {
    return PeerKey(hostname, AnyCharacter);
  }

  public PermissionData()
  {
    _entries = [];
    _entriesByKey = [];
    _groupsCache = [];
    _adminOverrideCache = [];
  }

  public PermissionData(List<PermissionEntry>? entries)
  {
    _entries = entries ?? [];
    _entriesByKey = ToDictionary(_entries);
    HasAdminRules = _entries.Any(entry => entry.admin != "");
    _groupsCache = [];
    _adminOverrideCache = [];
    RebuildGroupCache();
  }

  public List<PermissionEntry> Entries => _entries;

  public bool HasAdminRules { get; }

  public int Count => _entriesByKey.Count;

  public bool TryGetValue(string key, out PermissionEntry entry) => _entriesByKey.TryGetValue(key, out entry!);

  public PermissionEntry? FindGroup(string name) => TryGetValue(name, out var entry) && string.IsNullOrWhiteSpace(entry.id) ? entry : null;

  public PermissionEntry GetOrCreate(string key)
  {
    if (_entriesByKey.TryGetValue(key, out var entry))
      return entry;

    entry = new PermissionEntry() { name = key };


    _entries.Add(entry);
    _entriesByKey[key] = entry;
    _groupsCache[key] = [];
    return entry;
  }

  public bool AddGroup(PermissionEntry entry, string group)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    group = group?.Trim() ?? "";
    if (group == "")
      return false;

    tracked.groups ??= [];
    if (tracked.groups.Exists(raw => raw.Trim().Equals(group, StringComparison.OrdinalIgnoreCase)))
      return false;

    tracked.groups.Add(group);
    RebuildGroupCache();
    _adminOverrideCache.Clear();
    return true;
  }

  public bool RemoveGroup(PermissionEntry entry, string group)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    group = group?.Trim() ?? "";
    if (group == "")
      return false;

    if (tracked.groups == null)
      return false;

    var oldCount = tracked.groups.Count;
    tracked.groups.RemoveAll(raw => raw.Trim().Equals(group, StringComparison.OrdinalIgnoreCase));
    if (tracked.groups.Count == 0)
      tracked.groups = null;

    var changed = oldCount != (tracked.groups?.Count ?? 0);
    if (changed)
    {
      RebuildGroupCache();
      _adminOverrideCache.Clear();
    }

    return changed;
  }

  public bool ClearGroups(PermissionEntry entry)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    if (tracked.groups == null || tracked.groups.Count == 0)
      return false;

    tracked.groups = null;
    RebuildGroupCache();
    _adminOverrideCache.Clear();
    return true;
  }

  public bool SetFeaturePermission(PermissionEntry entry, string section, string feature, PermissionManager.FeaturePermission permission)
  {
    if (!TryGetTrackedEntry(entry, out var _, out var tracked))
      return false;

    section = section?.Trim().ToLowerInvariant() ?? "";
    feature = feature?.Trim() ?? "";
    if (section == "" || feature == "")
      throw new InvalidOperationException("Missing section or feature name.");

    tracked.features ??= [];
    if (!tracked.features.TryGetValue(section, out var features))
    {
      features = [];
      tracked.features[section] = features;
    }

    var suffix = PermissionToSuffix(permission);
    var replacement = suffix == "yes" ? feature : $"{feature}: {suffix}";
    var already = features.Exists(raw => raw.Equals(replacement, StringComparison.OrdinalIgnoreCase));
    var oldCount = features.Count;
    features.RemoveAll(raw => IsMatchingFeature(raw, feature));
    features.Add(replacement);
    return !already || oldCount != features.Count;
  }

  public bool ClearFeature(PermissionEntry entry, string section, string feature)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    section = section?.Trim().ToLowerInvariant() ?? "";
    feature = feature?.Trim() ?? "";
    if (section == "" || feature == "")
      throw new InvalidOperationException("Missing section or feature name.");

    if (tracked.features == null)
      return false;
    if (!tracked.features.TryGetValue(section, out var features))
      return false;

    var oldCount = features.Count;
    features.RemoveAll(raw => IsMatchingFeature(raw, feature));
    if (features.Count == 0)
      tracked.features.Remove(section);
    if (tracked.features.Count == 0)
      tracked.features = null;

    return oldCount != features.Count;
  }

  public bool SetCommandPermission(PermissionEntry entry, string command, PermissionManager.FeaturePermission permission)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    command = command?.Trim() ?? "";
    if (command == "")
      throw new InvalidOperationException("Missing command name.");

    tracked.commands ??= [];

    var suffix = PermissionToSuffix(permission);
    var replacement = suffix == "yes" ? command : $"{command}: {suffix}";
    var already = tracked.commands.Exists(raw => raw.Equals(replacement, StringComparison.OrdinalIgnoreCase));
    var oldCount = tracked.commands.Count;
    tracked.commands.RemoveAll(raw => IsMatchingCommand(raw, command));
    tracked.commands.Add(replacement);
    return !already || oldCount != tracked.commands.Count;
  }

  public bool ClearCommand(PermissionEntry entry, string command)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    command = command?.Trim() ?? "";
    if (command == "")
      throw new InvalidOperationException("Missing command name.");

    if (tracked.commands == null)
      return false;

    var oldCount = tracked.commands.Count;
    tracked.commands.RemoveAll(raw => IsMatchingCommand(raw, command));
    var newCount = tracked.commands.Count;
    if (tracked.commands.Count == 0)
      tracked.commands = null;
    return oldCount != newCount;
  }

  public bool ClearAll(PermissionEntry entry)
  {
    if (!TryGetTrackedEntry(entry, out _, out var tracked))
      return false;

    var groupChanged = ClearGroups(tracked);
    var changed = groupChanged;
    if (tracked.commands != null)
    {
      tracked.commands = null;
      changed = true;
    }
    if (tracked.features != null)
    {
      tracked.features = null;
      changed = true;
    }
    if (!string.IsNullOrWhiteSpace(tracked.admin))
    {
      tracked.admin = "";
      _adminOverrideCache.Clear();
      changed = true;
    }
    return changed;
  }

  public bool HasGroup(string key, string group)
  {
    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(group))
      return false;

    if (!_groupsCache.TryGetValue(key, out var groups))
      return false;

    return groups.Contains(group.Trim().ToLowerInvariant());
  }

  public bool HasGroup(string hostname, string characterId, string group)
  {
    var exactKey = PeerKey(hostname, characterId);
    if (exactKey == "")
      return false;

    if (HasGroup(exactKey, group))
      return true;

    var wildcardKey = PeerWildcardKey(hostname);
    return HasGroup(wildcardKey, group);
  }

  private static bool IsMatchingFeature(string raw, string feature)
  {
    var split = Parse.Kvp(raw, ':');
    return split.Key.Trim().Equals(feature.Trim(), StringComparison.OrdinalIgnoreCase);
  }

  private static bool IsMatchingCommand(string raw, string command)
  {
    var split = Parse.Kvp(raw, ':');
    return split.Key.Trim().Equals(command.Trim(), StringComparison.OrdinalIgnoreCase);
  }

  private static string PermissionToSuffix(PermissionManager.FeaturePermission permission)
  {
    return permission switch
    {
      PermissionManager.FeaturePermission.No => "no",
      PermissionManager.FeaturePermission.Force => "force",
      _ => "yes"
    };
  }

  public void RebuildGroupCache()
  {
    _groupsCache.Clear();
    foreach (var key in _entriesByKey.Keys)
      RefreshGroupCache(key);
  }

  public void RefreshGroupCache(string key)
  {
    if (string.IsNullOrWhiteSpace(key))
      return;

    if (!_entriesByKey.ContainsKey(key))
    {
      _groupsCache.Remove(key);
      return;
    }

    HashSet<string> resolved = new(StringComparer.OrdinalIgnoreCase);
    HashSet<string> visitedPath = new(StringComparer.OrdinalIgnoreCase);
    AddResolvedGroups(key, resolved, visitedPath);
    _groupsCache[key] = resolved;
  }

  private void AddResolvedGroups(string key, HashSet<string> resolved, HashSet<string> visitedPath)
  {
    if (!visitedPath.Add(key))
      return;

    if (!_entriesByKey.TryGetValue(key, out var entry) || entry.groups == null)
    {
      visitedPath.Remove(key);
      return;
    }

    foreach (var rawGroup in entry.groups)
    {
      var group = rawGroup.Trim().ToLowerInvariant();
      if (group == "")
        continue;

      resolved.Add(group);
      AddResolvedGroups(group, resolved, visitedPath);
    }

    visitedPath.Remove(key);
  }


  public bool UpdatePeer(string hostname, string characterId, string playerName)
  {
    var key = PeerKey(hostname, characterId);
    if (key == "")
      return false;

    var entry = GetOrCreate(key);
    var updated = false;
    updated |= UpdateString(entry, e => e.name, (e, value) => e.name = value, playerName);
    if (entry.id == "")
      updated |= UpdateString(entry, e => e.id, (e, value) => e.id = value, hostname);
    updated |= UpdateString(entry, e => e.character, (e, value) => e.character = value, characterId);
    return updated;
  }

  public PermissionManager Resolve(string hostname, string characterId)
  {
    bool isAdmin = ZNet.instance.IsAdmin(hostname);
    var resolved = new PermissionManager(isAdmin);
    var chain = BuildResolutionChain(hostname, characterId);
    for (int i = 0; i < chain.Count; ++i)
      resolved.AddEntry(chain[i]);
    return resolved;
  }

  public bool? ResolveAdminOverride(string hostname, string characterId)
  {
    var cacheKey = PeerKey(hostname, characterId);
    if (cacheKey == "")
      return null;

    if (_adminOverrideCache.TryGetValue(cacheKey, out var cached))
      return cached;

    var chain = BuildResolutionChain(hostname, characterId);
    bool? isAdmin = null;
    for (int i = 0; i < chain.Count; ++i)
    {
      var admin = chain[i].admin?.Trim().ToLowerInvariant() ?? "";
      if (admin == "yes")
        isAdmin = true;
      else if (admin == "no")
        isAdmin = false;
    }

    _adminOverrideCache[cacheKey] = isAdmin;
    return isAdmin;
  }

  public bool? ResolveAdminOverride(string hostname)
  {
    return ResolveAdminOverride(hostname, AnyCharacter);
  }

  private List<PermissionEntry> BuildResolutionChain(string hostname, string characterId)
  {
    List<PermissionEntry> result = [];
    HashSet<string> visitedPath = new(StringComparer.OrdinalIgnoreCase);
    HashSet<string> addedEntries = new(StringComparer.OrdinalIgnoreCase);
    AddEntryWithParents("Everyone", result, visitedPath, addedEntries);

    var wildcardKey = PeerWildcardKey(hostname);
    if (wildcardKey != "")
      AddEntryWithParents(wildcardKey, result, visitedPath, addedEntries);

    var playerKey = PeerKey(hostname, characterId);
    AddEntryWithParents(playerKey, result, visitedPath, addedEntries);
    return result;
  }

  private void AddEntryWithParents(string key, List<PermissionEntry> result, HashSet<string> visitedPath, HashSet<string> addedEntries)
  {
    if (!_entriesByKey.TryGetValue(key, out var entry))
      return;

    AddGroupChains(entry.groups, result, visitedPath, addedEntries);

    if (addedEntries.Contains(key))
      return;

    addedEntries.Add(key);
    result.Add(entry);
  }

  private void AddGroupChains(List<string>? groupNames, List<PermissionEntry> result, HashSet<string> visitedPath, HashSet<string> addedEntries)
  {
    if (groupNames == null)
      return;

    foreach (var groupName in groupNames)
      AddGroupChain(groupName, result, visitedPath, addedEntries);
  }

  private void AddGroupChain(string groupName, List<PermissionEntry> result, HashSet<string> visitedPath, HashSet<string> addedEntries)
  {
    groupName = groupName.Trim();
    if (string.IsNullOrWhiteSpace(groupName))
      return;

    if (visitedPath.Contains(groupName))
      return;

    if (!_entriesByKey.TryGetValue(groupName, out var groupEntry))
      return;

    visitedPath.Add(groupName);
    AddGroupChains(groupEntry.groups, result, visitedPath, addedEntries);

    if (!addedEntries.Contains(groupName))
    {
      addedEntries.Add(groupName);
      result.Add(groupEntry);
    }

    visitedPath.Remove(groupName);
  }

  private static bool UpdateString(PermissionEntry entry, Func<PermissionEntry, string> getter, Action<PermissionEntry, string> setter, string value)
  {
    if (getter(entry) == value)
      return false;
    setter(entry, value);
    return true;
  }

  private static string EntryKey(PermissionEntry entry)
  {
    var key = PeerKey(entry.id, entry.character);
    if (key != "")
      return key;

    if (!string.IsNullOrWhiteSpace(entry.id))
      return PeerWildcardKey(entry.id);

    return entry.name;
  }

  public static bool IsPeerChanged(HashSet<string> changedKeys, string hostname, string characterId)
  {
    var key = PeerKey(hostname, characterId);
    if (key == "")
      return false;

    if (changedKeys.Contains(key))
      return true;

    var wildcardKey = PeerWildcardKey(hostname);
    return changedKeys.Contains(wildcardKey);
  }

  private bool TryGetTrackedEntry(PermissionEntry? entry, out string key, out PermissionEntry tracked)
  {
    key = "";
    tracked = null!;
    if (entry == null)
      return false;

    key = EntryKey(entry);
    if (string.IsNullOrWhiteSpace(key))
      return false;

    if (!_entriesByKey.TryGetValue(key, out tracked!))
      return false;

    return true;
  }

  private static Dictionary<string, PermissionEntry> ToDictionary(List<PermissionEntry> entries)
  {
    Dictionary<string, PermissionEntry> result = new(StringComparer.OrdinalIgnoreCase);
    foreach (var entry in entries.ToList())
    {
      var key = EntryKey(entry);
      if (string.IsNullOrWhiteSpace(key))
        continue;
      if (result.TryGetValue(key, out var previous))
      {
        if (!HasRules(entry))
        {
          entries.Remove(entry);
          continue;
        }
        if (HasRules(previous))
          Log.Warning($"{PermissionLoader.FileName}: \"{entry.name}\" has multiple entries, only the last one is used.");
        else
          entries.Remove(previous);
      }
      result[key] = entry;
    }
    return result;
  }

  private static bool HasRules(PermissionEntry entry) => entry.admin != "" || !IsNullOrEmpty(entry.groups) || !IsNullOrEmpty(entry.features) || !IsNullOrEmpty(entry.commands);

  private static bool IsNullOrEmpty(List<string>? value) => value == null || value.Count == 0;
  private static bool IsNullOrEmpty(Dictionary<string, List<string>>? value) => value == null || value.Count == 0;

  private static bool EqualStringList(List<string>? a, List<string>? b)
  {
    if (IsNullOrEmpty(a) && IsNullOrEmpty(b)) return true;
    if (a == null || b == null) return false;
    if (a.Count != b.Count) return false;
    for (int i = 0; i < a.Count; ++i)
    {
      if (a[i] != b[i]) return false;
    }
    return true;
  }

  private static bool EqualFeatures(Dictionary<string, List<string>>? a, Dictionary<string, List<string>>? b)
  {
    if (IsNullOrEmpty(a) && IsNullOrEmpty(b)) return true;
    if (a == null || b == null) return false;
    if (a.Count != b.Count) return false;
    foreach (var kvp in a)
    {
      if (!b.TryGetValue(kvp.Key, out var other)) return false;
      if (!EqualStringList(kvp.Value, other)) return false;
    }
    return true;
  }

  private static bool EqualEntry(PermissionEntry? a, PermissionEntry? b)
  {
    if (ReferenceEquals(a, b)) return true;
    if (a == null || b == null) return false;
    if (a.id != b.id) return false;
    if (a.name != b.name) return false;
    if (a.character != b.character) return false;
    if (a.admin != b.admin) return false;
    if (!EqualStringList(a.groups, b.groups)) return false;
    if (!EqualFeatures(a.features, b.features)) return false;
    if (!EqualStringList(a.commands, b.commands)) return false;
    return true;
  }

  public static HashSet<string> ChangedKeys(Dictionary<string, PermissionEntry> oldData, Dictionary<string, PermissionEntry> newData)
  {
    HashSet<string> changed = [];
    foreach (var kvp in oldData)
    {
      if (!newData.TryGetValue(kvp.Key, out var next) || !EqualEntry(kvp.Value, next))
        changed.Add(kvp.Key);
    }
    foreach (var key in newData.Keys)
    {
      if (!oldData.ContainsKey(key))
        changed.Add(key);
    }
    return changed;
  }

  public static HashSet<string> ChangedKeys(PermissionData oldData, PermissionData newData)
  {
    return ChangedKeys(oldData._entriesByKey, newData._entriesByKey);
  }

  public static bool HasGroupChanges(HashSet<string> changedKeys, Dictionary<string, PermissionEntry> oldData, Dictionary<string, PermissionEntry> newData)
  {
    foreach (var key in changedKeys)
    {
      if (IsGroupEntry(SelectEntry(key, oldData, newData)))
        return true;
    }
    return false;
  }

  public static bool HasGroupChanges(HashSet<string> changedKeys, PermissionData oldData, PermissionData newData)
  {
    return HasGroupChanges(changedKeys, oldData._entriesByKey, newData._entriesByKey);
  }

  private static PermissionEntry? SelectEntry(string key, Dictionary<string, PermissionEntry> oldData, Dictionary<string, PermissionEntry> newData)
  {
    if (newData.TryGetValue(key, out var next))
      return next;
    if (oldData.TryGetValue(key, out var previous))
      return previous;
    return null;
  }

  private static bool IsGroupEntry(PermissionEntry? entry)
  {
    if (entry == null)
      return false;
    var isPeer = !string.IsNullOrWhiteSpace(entry.id);
    if (isPeer)
      return false;
    return !string.IsNullOrWhiteSpace(entry.name);
  }
}
