using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Service;

namespace ServerDevcommands;

public class PermissionEntry
{
  [DefaultValue("")]
  public string id = "";
  [DefaultValue("")]
  public string name = "";
  [DefaultValue("")]
  public string character = "";
  [DefaultValue("")]
  // Optional admin override. Empty keeps normal admin check,
  // "yes" or "no" force admin on/off.
  public string admin = "";
  // Runtime list of inherited groups.
  // In YAML this is stored as a list under the `groups` key.
  public List<string>? groups = null;
  // Runtime map for feature sections. In YAML each non-reserved top-level key is a
  // map of feature -> yes/no/force.
  public Dictionary<string, List<string>>? features = null;
  // Runtime list where each item is "command" or "command: no/force".
  // In YAML this is stored as a map of command -> yes/no/force.
  public List<string>? commands = null;
}
public static class PermissionYaml
{
  private static readonly HashSet<string> ReservedKeys = ["id", "name", "character", "admin", "groups", "commands"];

  public static string SerializeEntries(List<PermissionEntry> entries)
  {
    List<Dictionary<string, object>> mapped = [];
    foreach (var entry in entries)
      mapped.Add(SerializeEntry(entry));
    return Yaml.Serializer().Serialize(mapped);
  }

  public static List<PermissionEntry>? DeserializeEntries(string value, out bool valid)
  {
    valid = true;
    try
    {
      var rows = Yaml.Deserializer().Deserialize<List<Dictionary<string, object>>>(value);
      if (rows == null) return [];
      rows = rows.Select(row => new Dictionary<string, object>(row, StringComparer.OrdinalIgnoreCase)).ToList();
      foreach (var row in rows)
        valid &= IsValid(row);
      return rows.Select(ParseEntry).ToList();
    }
    catch (Exception ex)
    {
      valid = false;
      Log.Error($"{PermissionLoader.FileName}: {Yaml.ErrorMessage(ex)}");
      return null;
    }
  }

  private static bool IsValid(Dictionary<string, object> raw)
  {
    var valid = true;
    foreach (var kvp in raw)
    {
      var hint = GetHint(kvp.Key.Trim().ToLowerInvariant(), kvp.Value);
      if (hint == "")
        continue;

      string[] names = [ReadScalar(raw, "name"), ReadScalar(raw, "character"), ReadScalar(raw, "id")];
      Log.Warning($"{PermissionLoader.FileName}: \"{kvp.Key}\" of \"{names.FirstOrDefault(name => name != "")}\" is not valid, use {hint}. The file is not saved until this is fixed.");
      valid = false;
    }
    return valid;
  }

  private static string GetHint(string key, object? value) => key switch
  {
    "id" or "name" or "character" => IsScalar(value) ? "" : "a single value",
    "admin" => value is null or "" || IsScalar(value) && NormalizeAdmin(value.ToString()) != "" ? "" : "\"yes\" or \"no\"",
    "groups" => IsScalar(value) || value is IList list && list.Cast<object>().All(IsScalar) ? "" : "\"- name\"",
    _ => value is null or "" || value is IDictionary map && map.Values.Cast<object>().All(IsScalar) ? "" : "\"name: yes\" without a dash",
  };

  private static bool IsScalar(object? value) => value is string or not IEnumerable;

  private static Dictionary<string, object> SerializeEntry(PermissionEntry entry)
  {
    Dictionary<string, object> mapped = [];

    if (!string.IsNullOrWhiteSpace(entry.id)) mapped["id"] = entry.id;
    if (!string.IsNullOrWhiteSpace(entry.name)) mapped["name"] = entry.name;
    if (!string.IsNullOrWhiteSpace(entry.character)) mapped["character"] = entry.character;
    var admin = NormalizeAdmin(entry.admin);
    if (admin != "") mapped["admin"] = admin;
    if (entry.groups != null && entry.groups.Count > 0)
      mapped["groups"] = entry.groups;

    if (entry.features != null)
    {
      foreach (var section in entry.features.OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase))
      {
        if (section.Value.Count == 0)
          continue;
        var featureMap = ToPermissionMap(section.Value);
        if (featureMap.Count > 0)
          mapped[section.Key] = featureMap;
      }
    }

    if (entry.commands != null && entry.commands.Count > 0)
    {
      var commandMap = ToPermissionMap(entry.commands);
      if (commandMap.Count > 0)
        mapped["commands"] = commandMap;
    }

    return mapped;
  }

  private static PermissionEntry ParseEntry(Dictionary<string, object> raw)
  {
    PermissionEntry entry = new()
    {
      id = ReadScalar(raw, "id"),
      name = ReadScalar(raw, "name"),
      character = ReadScalar(raw, "character"),
      admin = ReadAdmin(raw, "admin"),
      groups = ReadStringList(raw, "groups"),
      commands = ReadPermissionList(raw, "commands")
    };

    Dictionary<string, List<string>> features = [];
    foreach (var kvp in raw)
    {
      var key = kvp.Key?.Trim() ?? "";
      if (key == "")
        continue;
      if (ReservedKeys.Contains(key.ToLowerInvariant()))
        continue;

      var parsed = ToPermissionList(kvp.Value);
      if (parsed.Count == 0)
        continue;
      features[key.ToLowerInvariant()] = parsed;
    }

    if (features.Count > 0)
      entry.features = features;

    if (entry.commands != null && entry.commands.Count == 0)
      entry.commands = null;

    if (entry.groups != null && entry.groups.Count == 0)
      entry.groups = null;

    return entry;
  }

  private static string ReadScalar(Dictionary<string, object> raw, string key)
  {
    if (!raw.TryGetValue(key, out var value))
      return "";
    return value?.ToString()?.Trim() ?? "";
  }

  private static List<string>? ReadPermissionList(Dictionary<string, object> raw, string key)
  {
    if (!raw.TryGetValue(key, out var value))
      return null;
    return ToPermissionList(value);
  }

  private static List<string>? ReadStringList(Dictionary<string, object> raw, string key)
  {
    if (!raw.TryGetValue(key, out var value))
      return null;
    return ToStringList(value);
  }

  private static string ReadAdmin(Dictionary<string, object> raw, string key)
  {
    if (!raw.TryGetValue(key, out var value))
      return "";

    return NormalizeAdmin(value?.ToString() ?? "");
  }

  private static string NormalizeAdmin(string value)
  {
    var parsed = value?.Trim().ToLowerInvariant() ?? "";
    return parsed switch
    {
      "yes" => "yes",
      "true" => "yes",
      "1" => "yes",
      "no" => "no",
      "false" => "no",
      "0" => "no",
      _ => "",
    };
  }

  private static List<string> ToStringList(object? value)
  {
    List<string> result = [];
    if (value is IList<object> objectList)
    {
      foreach (var item in objectList)
      {
        var text = item?.ToString()?.Trim() ?? "";
        if (text != "")
          result.Add(text);
      }
      return result;
    }

    if (value is IList<string> stringList)
    {
      foreach (var item in stringList)
      {
        var text = item?.Trim() ?? "";
        if (text != "")
          result.Add(text);
      }
      return result;
    }

    var single = value?.ToString()?.Trim() ?? "";
    if (single != "")
      result.Add(single);
    return result;
  }

  private static List<string> ToPermissionList(object? value)
  {
    Dictionary<string, string> map = [];
    if (value is IDictionary<object, object> objectMap)
    {
      foreach (var kvp in objectMap)
      {
        var key = kvp.Key?.ToString()?.Trim() ?? "";
        if (key == "")
          continue;
        var permission = kvp.Value?.ToString()?.Trim() ?? "";
        map[key] = permission;
      }
    }
    else if (value is IDictionary<string, object> stringMap)
    {
      foreach (var kvp in stringMap)
      {
        var key = kvp.Key?.Trim() ?? "";
        if (key == "")
          continue;
        var permission = kvp.Value?.ToString()?.Trim() ?? "";
        map[key] = permission;
      }
    }

    List<string> result = [];
    foreach (var kvp in map)
    {
      var key = kvp.Key.Trim();
      if (key == "")
        continue;
      var permission = kvp.Value.Trim();
      if (permission == "" || permission.Equals("yes", StringComparison.OrdinalIgnoreCase))
        result.Add(key);
      else
        result.Add($"{key}: {permission}");
    }
    return result;
  }

  private static Dictionary<string, string> ToPermissionMap(List<string> values)
  {
    Dictionary<string, string> mapped = [];
    foreach (var value in values)
    {
      var split = Parse.Kvp(value, ':');
      var key = split.Key.Trim();
      if (key == "")
        continue;

      var permission = split.Value.Trim().ToLowerInvariant();
      if (permission == "")
        permission = "yes";
      mapped[key] = permission;
    }
    return mapped;
  }
}
