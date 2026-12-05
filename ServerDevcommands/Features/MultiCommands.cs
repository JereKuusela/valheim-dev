using System;
using System.Collections.Generic;
using System.Linq;

namespace ServerDevcommands;

public class MultiCommands(Terminal terminal, string[] commands)
{
  public static string[] Split(string text) => Settings.MultiCommand ? text.Split(';').Select(s => s.Trim()).ToArray() : [text];
  private static readonly List<MultiCommands> Groups = [];
  public static void Handle(Terminal terminal, string[] commands)
  {
    MultiCommands cmd = new(terminal, commands);
    cmd.Run(0);
    if (cmd.IsDone()) return;
    Groups.Add(cmd);
  }
  public static void Execute(float dt)
  {
    for (var i = 0; i < Groups.Count; i++)
    {
      RedirectOutput.Target = Groups[i].Target;
      try
      {
        Groups[i].Run(dt);
      }
      finally
      {
        RedirectOutput.Target = null;
      }
      if (Groups[i].IsDone())
      {
        Groups.RemoveAt(i);
        i--;
      }
    }
  }


  private readonly Queue<string> Commands = new(commands);
  private readonly Terminal Terminal = terminal;
  private readonly ZRpc? Target = RedirectOutput.Target;
  private float WaitTimer = 0f;

  public bool IsDone() => Commands.Count() == 0;

  public void Run(float dt)
  {
    if (WaitTimer > -0.01)
      WaitTimer -= dt;
    // Another check to execute at the same frame as the timer is done.
    if (WaitTimer > -0.01)
      return;
    while (Commands.Count() > 0)
    {
      var command = Commands.Dequeue();
      if (command.StartsWith("wait ", StringComparison.InvariantCultureIgnoreCase))
      {
        var args = command.Split(' ');
        if (args.Length < 2) continue;
        WaitTimer = float.Parse(args[1]) / 1000f;
        // Might need some tweaks to take in account frame time.
        break;
      }
      Terminal.TryRunCommand(command);
    }
  }

  public static void ClearGroups() => Groups.Clear();
}