using System;
using System.Collections.Generic;
using Service;

namespace ServerDevcommands;

public class KillRemoveExclusions
{
  private readonly HashSet<int> prefabs = [];
  private readonly HashSet<string> components = [];
  private Heightmap.Biome biomes = Heightmap.Biome.None;

  public KillRemoveExclusions()
  {
    foreach (var item in Settings.KillRemoveExclusions)
    {
      var ids = Selector.GetAllPrefabs([item]);
      if (item.Contains("*") || ids.Count > 0)
        prefabs.UnionWith(ids);
      else if (Enum.TryParse<Heightmap.Biome>(item, true, out var biome))
        biomes |= biome;
      else
        components.Add(item);
    }
  }

  public bool Contains(ZNetView view)
  {
    if (!Selector.IsValid(view)) return false;
    if (prefabs.Contains(view.GetZDO().GetPrefab())) return true;
    if ((Heightmap.FindBiome(view.transform.position) & biomes) != 0) return true;
    return components.Count > 0 && ComponentInfo.HasComponent(view, components);
  }
}
