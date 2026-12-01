using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
namespace ServerDevcommands;
[HarmonyPatch(typeof(Player), nameof(Player.Update))]
public class DisableDebugModeKeys
{
  static bool ToggleFly(Player player) => !Settings.IsDebugModeKeyDisabled("fly") && player.ToggleDebugFly();
  static bool ToggleNoCost(Player player) => !Settings.IsDebugModeKeyDisabled("nocost") && player.ToggleNoPlacementCost();
  static void RunCommand(Terminal terminal, string text, bool silentFail, bool skipAllowedCheck)
  {
    if (!Settings.IsDebugModeKeyDisabled(text)) terminal.TryRunCommand(text, silentFail, skipAllowedCheck);
  }
  static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    var tryRunCommand = AccessTools.Method(typeof(Terminal), nameof(Terminal.TryRunCommand));
    return new CodeMatcher(instructions)
         .MatchStartForward(new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(Player), nameof(Player.ToggleDebugFly))))
         .SetAndAdvance(OpCodes.Call, Transpilers.EmitDelegate(ToggleFly).operand)
         .MatchStartForward(new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(Player), nameof(Player.ToggleNoPlacementCost))))
         .SetAndAdvance(OpCodes.Call, Transpilers.EmitDelegate(ToggleNoCost).operand)
         .MatchStartForward(new CodeMatch(OpCodes.Ldstr, "killenemies"))
         .MatchStartForward(new CodeMatch(OpCodes.Callvirt, tryRunCommand))
         .SetAndAdvance(OpCodes.Call, Transpilers.EmitDelegate(RunCommand).operand)
         .MatchStartForward(new CodeMatch(OpCodes.Ldstr, "removedrops"))
         .MatchStartForward(new CodeMatch(OpCodes.Callvirt, tryRunCommand))
         .SetAndAdvance(OpCodes.Call, Transpilers.EmitDelegate(RunCommand).operand)
         .InstructionEnumeration();
  }
}
