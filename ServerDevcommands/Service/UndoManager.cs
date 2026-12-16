using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Service;
namespace ServerDevcommands;

public interface IUndoAction
{
  string Undo();
  string Redo();
}
public class UndoManager
{
  private static readonly BindingFlags Binding = BindingFlags.Instance | BindingFlags.Public;
  private static List<object> History = [];
  private static int Index = -1;
  private static bool Executing = false;
  public static int MaxSteps = 50;

  public static void Clear()
  {
    History.Clear();
    Index = -1;
    Executing = false;
  }

  public static void Add(IUndoAction action)
  {
    Add((object)action);
  }
  ///<summary>Intended to be used with reflection.</summary>
  private static void Add(object action)
  {
    // During undo/redo more steps won't be added.
    if (Executing) return;
    if (History.Count > MaxSteps - 1)
      History = History.Skip(History.Count - MaxSteps + 1).ToList();
    if (Index < History.Count - 1)
      History = History.Take(Index + 1).ToList();
    History.Add(action);
    Index = History.Count - 1;
  }

  public static object? Peek() => Executing || Index < 0 ? null : History[Index];

  public static void DiscardRedo()
  {
    if (!Executing && Index < History.Count - 1)
      History.RemoveRange(Index + 1, History.Count - Index - 1);
  }

  public static bool Undo(Terminal terminal)
  {
    if (Index < 0)
    {
      Helper.AddMessage(terminal, "Nothing to undo.");
      return false;
    }
    Executing = true;
    try
    {
      var obj = History[Index];
      var message = obj.GetType().GetMethod("Undo", Binding).Invoke(obj, null);
      if (string.IsNullOrEmpty((string)message))
        message = obj.GetType().GetMethod("UndoMessage", Binding).Invoke(obj, null);
      Helper.AddMessage(terminal, (string)message);
    }
    catch (Exception e) { Log.Warning(e.ToString()); }
    Index--;
    Executing = false;
    return true;
  }
  public static bool Redo(Terminal terminal)
  {
    if (Index < History.Count - 1)
    {
      Executing = true;
      Index++;
      try
      {
        var obj = History[Index];
        var message = obj.GetType().GetMethod("Redo", Binding).Invoke(obj, null);
        if (string.IsNullOrEmpty((string)message))
          message = obj.GetType().GetMethod("RedoMessage", Binding).Invoke(obj, null);
        Helper.AddMessage(terminal, (string)message);
      }
      catch (Exception e) { Log.Warning(e.ToString()); }
      Executing = false;
      return true;
    }
    Helper.AddMessage(terminal, "Nothing to redo.");
    return false;
  }
}
