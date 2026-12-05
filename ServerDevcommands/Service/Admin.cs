using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
namespace ServerDevcommands;
///<summary>Admin checker for devcommands.</summary>
public static class Admin
{
  ///<summary>Is admin status currently being checked.</summary>
  public static bool Checking { get; set; }

  ///<summary>Admin status is checked by issuing a dummy unban command.</summary>
  private static void Check()
  {
    if (!ZNet.instance) return;
    Checking = true;
    PermissionManager.Instance.ResetToDefaults();
    if (ZNet.instance.IsServer())
      OnSuccess();
    else
    {
      // Player ID is not sent on connection, so it must be sent here to avoid race condition.
      ZNet.instance.Unban("admintest_" + GetPlayerId());
    }
  }
  private static long GetPlayerId()
  {
    var id = Game.instance.GetPlayerProfile().GetPlayerID();
    if (id != 0) return id;
    id = Player.m_localPlayer?.GetPlayerID() ?? 0;
    return id;
  }
  ///<summary>Verifies the admin status with a given text. Shouldn't be called directly.</summary>
  public static bool Verify(string text)
  {
    if (text == "Unbanning user admintest_" + GetPlayerId())
      OnSuccess();
    else if (text == "You are not admin")
      OnFail();
    else
      return false;
    return true;
  }

  ///<summary>Receives permissions from the server via RPC. Shouldn't be called directly.</summary>
  public static void ReceivePermissions(ZRpc rpc, ZPackage pkg)
  {
    PermissionManager.Instance.Read(pkg);
    if (PermissionManager.Instance.IsAdmin)
      OnSuccess();
    else
      OnFail();
  }

  ///<summary>Automatic check at the start of joining servers. Shouldn't be called directly.</summary>
  public static void AutomaticCheck()
  {
    if (!Settings.AutoDevcommands) return;
    Check();
  }

  public static void OnSuccess()
  {
    Checking = false;
    // Duplicate but must be set before IsAdmin so that proper status is notified.
    DevcommandsCommand.SetCheats(true);
    PermissionManager.Instance.IsAdmin = true;
    DevcommandsCommand.Set(true);
    Console.instance.AddString("Authorized to use devcommands.");
    ServerExecution.RequestIds();
  }

  private static void OnFail()
  {
    Checking = false;
    Console.instance.AddString("Unauthorized to use devcommands.");
  }

  ///<summary>Checks for admin status. Terminal is used for the output.</summary>
  public static void ManualCheck()
  {
    Check();
  }

  ///<summary>Resets the admin status when joining servers. Shouldn't be called directly.</summary>
  public static void Reset()
  {
    Checking = false;
    DevcommandsCommand.Set(false);
  }
}

[HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_RemotePrint))]
public class ZNet_RPC_RemotePrint
{
  static bool Prefix(string text)
  {
    if (!Admin.Checking) return true;
    bool wasCheck = Admin.Verify(text);
    return !wasCheck;
  }
}

[HarmonyPatch(typeof(Game), nameof(Game.Start))]
public class AdminReset
{
  static void Postfix()
  {
    Admin.Reset();
  }
}

[HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
public class AdminCheck
{
  static void Postfix()
  {
    if (Game.instance.m_firstSpawn && ZNet.instance.IsServer())
      Admin.AutomaticCheck();
    else
    {
      DevcommandsCommand.EnableAutoFeatures();
      DevcommandsCommand.RunPendingAutoExec();
    }
  }
}


[HarmonyPatch(typeof(ZNet), nameof(ZNet.ListContainsId))]
public class ListContainsId
{
  static bool Prefix(ZNet __instance, SyncedList list, string idString, ref bool __result)
  {
    if (list != __instance.m_adminList) return true;

    if (AdminCommands.Allowed.HasValue)
    {
      __result = AdminCommands.Allowed.Value;
      AdminCommands.Allowed = null;
      return false;
    }

    // Only override admin status when an explicit permissions override exists.
    if (!PermissionLoader.Data.HasAdminRules)
      return true;

    var peer = PermissionLoader.FindPeer(idString);
    var adminOverride = peer == null ? PermissionLoader.Data.ResolveAdminOverride(idString) : PermissionLoader.ResolveAdminOverride(peer);
    if (!adminOverride.HasValue)
      return true;

    __result = adminOverride.Value;
    return false;
  }
}

[HarmonyPatch]
public class AdminCommands
{
  public static bool? Allowed;

  static IEnumerable<MethodBase> TargetMethods() =>
  [
    AccessTools.Method(typeof(ZNet), nameof(ZNet.RPC_Save)),
    AccessTools.Method(typeof(ZNet), nameof(ZNet.RPC_Kick)),
    AccessTools.Method(typeof(ZNet), nameof(ZNet.RPC_Ban)),
    AccessTools.Method(typeof(ZNet), nameof(ZNet.RPC_Unban)),
    AccessTools.Method(typeof(ZNet), nameof(ZNet.RPC_PrintBanned)),
  ];

  static void Prefix(ZNet __instance, MethodBase __originalMethod, object[] __args)
  {
    if (!__instance.IsServer() || __args[0] is not ZRpc rpc) return;
    var user = __args.Length > 1 ? (string)__args[1] : "";
    if (user.StartsWith("admintest", StringComparison.Ordinal)) return;
    var peer = __instance.GetPeer(rpc);
    if (peer == null) return;
    var name = __originalMethod.Name == nameof(ZNet.RPC_PrintBanned) ? "banned" : __originalMethod.Name.Substring(4).ToLowerInvariant();
    var permissions = PermissionLoader.Data.Resolve(rpc.GetSocket().GetHostName(), PermissionLoader.GetCharacterId(peer));
    Allowed = permissions.IsCommandAllowed(Terminal.commands[name], $"{name} {user}", true);
  }

  static void Finalizer() => Allowed = null;
}

[HarmonyPatch]
public class CharacterAdmin
{
  // Nothing in vanilla client seems to call this.
  [HarmonyPatch(typeof(ZNet), nameof(ZNet.SendPeerInfo)), HarmonyPrefix]
  static void SendCharacter(ZNet __instance, ZRpc rpc)
  {
    if (__instance.IsServer()) return;
    rpc.Invoke("PlayerID", Game.instance.GetPlayerProfile().GetPlayerID());
  }

  // Vanilla registers this too late, so handle it early here.
  [HarmonyPatch(typeof(ZNet), nameof(ZNet.OnNewConnection)), HarmonyPostfix]
  static void ReceiveCharacter(ZNet __instance, ZNetPeer peer)
  {
    if (!__instance.IsServer()) return;
    peer.m_rpc.Register<long>("PlayerID", __instance.RPC_PlayerID);
  }

  // Without mod, fallback needed for updating the ID.
  [HarmonyPatch(typeof(ZNet), nameof(ZNet.SendPlayerList)), HarmonyPostfix]
  static void UpdateCharacters(ZNet __instance)
  {
    if (!__instance.IsServer() || !PermissionLoader.Data.HasAdminRules) return;
    foreach (var peer in __instance.m_peers)
    {
      if (peer.IsReady() && peer.m_playerID == 0)
        PermissionLoader.GetCharacterId(peer);
    }
  }

  [HarmonyPatch(typeof(ZNet), nameof(ZNet.SendAdminList)), HarmonyPrefix]
  static bool SendAdminList(ZNet __instance)
  {
    if (!__instance.IsServer() || !PermissionLoader.Data.HasAdminRules) return true;
    List<string> admins = [.. __instance.m_adminList.GetList()];
    var peers = __instance.m_peers.Where(peer => peer.IsReady()).ToList();
    foreach (var peer in peers)
    {
      var isAdmin = PermissionLoader.ResolveAdminOverride(peer);
      if (!isAdmin.HasValue) continue;
      var id = PermissionData.FullId(peer.m_socket.GetHostName());
      admins.RemoveAll(admin => PermissionData.FullId(admin) == id);
      if (isAdmin.Value) admins.Add(id);
    }
    ZPackage pkg = new();
    pkg.Write(admins.Count);
    foreach (var admin in admins)
      pkg.Write(admin);
    foreach (var peer in peers)
      peer.m_rpc.Invoke("AdminList", pkg);
    return false;
  }
}
