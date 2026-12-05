using UnityEngine;

namespace ServerDevcommands;
public class RemoveDropsCommand
{
  public RemoveDropsCommand()
  {
    Terminal.ConsoleEvent action = (args) =>
    {
      var exclusions = new KillRemoveExclusions();
      var removed = 0;
      foreach (var drop in Object.FindObjectsByType<ItemDrop>(FindObjectsSortMode.None))
      {
        var fish = drop.GetComponent<Fish>();
        if ((fish && !fish.IsOutOfWater()) || drop.IsPiece()) continue;
        var view = drop.GetComponent<ZNetView>();
        if (!view || !view.IsValid() || !view.IsOwner()) continue;
        if (exclusions.Contains(view)) continue;
        view.Destroy();
        removed++;
      }
      Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, "Removed item drops: " + removed);
    };
    new Terminal.ConsoleCommand("removedrops", "remove all item-drops in area", Helper.Catch(action), hideBehindDevCommands: true);
    AutoComplete.RegisterEmpty("removedrops");
  }
}
