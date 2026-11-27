using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Flavor;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Runs;

namespace DirectConnectIP.QuickSl;

[HarmonyPatch(typeof(NPauseMenu), "_Ready")]
public static class PauseMenuQuickSlButtonPatch
{
    private static void Postfix(NPauseMenu __instance)
    {
        QuickSlUi.AddQuickSlButtons(__instance);
    }
}

[HarmonyPatch(typeof(RunManager), "LocalPlayerDisconnected")]
public static class RunManagerDisconnectQuickSlPatch
{
    private static void Prefix()
    {
        if (QuickSlCore.ExpectQuickSl)
        {
            QuickSlCore.OnLocalPlayerDisconnected();
        }
    }
}

[HarmonyPatch(typeof(RunManager), "ReturnToMainMenuWithError")]
public static class ReturnToMenuErrorQuickSlPatch
{
    private static bool Prefix()
    {
        if (!QuickSlCore.ExpectQuickSl && !QuickSlCore.HostPendingQuickSl) return true;

        Log.Info("[DirectConnectIP] 快速重开: 抑制断开错误提示，直接返回主菜单");
        TaskHelper.RunSafely(NGame.Instance.ReturnToMainMenu());
        return false;
    }
}

[HarmonyPatch(typeof(NModalContainer), "Add")]
public static class ModalSuppressQuickSlPatch
{
    private static bool Prefix(Godot.Node __0)
    {
        if (!QuickSlCore.IsQuickSlWindow) return true;

        if (__0 is NErrorPopup)
        {
            Log.Info("[DirectConnectIP] 快速重开: 抑制错误弹窗");
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(NGameOverScreen), "_Ready")]
public static class GameOverScreenQuickSlSkipPatch
{
    private static void Postfix(NGameOverScreen __instance)
    {
        if (QuickSlCore.IsQuickSlWindow)
        {
            TaskHelper.RunSafely(QuickSlCore.SkipGameOverScreenAsync(__instance));
        }
    }
}

[HarmonyPatch(typeof(NetClientGameService), "OnConnectedToHost")]
public static class ClientConnectedQuickSlPatch
{
    private static void Postfix(NetClientGameService __instance)
    {
        QuickSlCore.RecordConnectedHost(__instance);
    }
}

[HarmonyPatch(typeof(ReactionMessage), "Deserialize")]
public static class ReactionMessageQuickSlPatch
{
    private static void Postfix(ref ReactionMessage __instance)
    {
        if (QuickSlCore.TryParseSignalReaction(__instance, out var signal))
        {
            QuickSlCore.OnQuickSlSignal(signal);
        }
    }
}

[HarmonyPatch(typeof(NMainMenu), "_Ready")]
public static class MainMenuQuickSlRehostPatch
{
    private static void Postfix()
    {
        if (QuickSlCore.IsAutoQuickSlHost)
        {
            TaskHelper.RunSafely(QuickSlCore.AutoRehostAsync());
        }
    }
}

[HarmonyPatch(typeof(NMultiplayerLoadGameScreen), "OnSubmenuOpened")]
public static class LoadScreenQuickSlReadyPatch
{
    private static void Postfix(NMultiplayerLoadGameScreen __instance)
    {
        if (QuickSlCore.ExpectQuickSl || QuickSlCore.IsAutoQuickSlHost || QuickSlCore.IsHostAutoReadyPending)
        {
            TaskHelper.RunSafely(QuickSlCore.AutoReadyAsync(__instance));
        }
    }
}

[HarmonyPatch(typeof(NMultiplayerLoadGameScreen), "PlayerReadyChanged")]
public static class LoadScreenHostAutoReadyPatch
{
    private static void Postfix(NMultiplayerLoadGameScreen __instance)
    {
        QuickSlCore.CheckHostAutoReady(__instance);
    }
}

[HarmonyPatch(typeof(NCharacterSelectScreen), "OnSubmenuOpened")]
public static class CharacterSelectQuickSlReadyPatch
{
    private static void Postfix(NCharacterSelectScreen __instance)
    {
        if (QuickSlCore.ExpectQuickSl || QuickSlCore.IsAutoQuickSlHost)
        {
            TaskHelper.RunSafely(QuickSlCore.AutoReadyAsync(__instance));
        }
    }
}
