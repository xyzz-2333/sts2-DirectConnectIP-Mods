#nullable enable
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using DirectConnectIP.Network;
using DirectConnectIP.Network.Packets;
using DirectConnectIP.Patches.Menu;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Flavor;
using MegaCrit.Sts2.Core.Multiplayer.Transport.Steam;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace DirectConnectIP.QuickSl;

public static class QuickSlCore
{
    // Steam 房间没有模组数据包通道，借用 ReactionMessage 携带魔法坐标作为快速重开信号
    private const ReactionType SignalReactionType = ReactionType.Heart;
    private const float SignalX = 2.5f;
    private const float SignalYRestart = 2.5f;
    private const float SignalYAbandon = 1.5f;

    private static readonly FieldInfo? LoadScreenLobbyField =
        typeof(NMultiplayerLoadGameScreen).GetField("_runLobby", BindingFlags.Instance | BindingFlags.NonPublic);

    private static GameMode _pendingGameMode;
    private static bool _pendingIsCustom;
    private static int _pendingPlayerCount;
    private static bool _reconnectViaSteam;

    public static bool HostPendingQuickSl { get; private set; }
    public static bool IsAutoQuickSlHost { get; private set; }
    public static bool IsHostAutoReadyPending { get; private set; }
    public static bool IsAbandonRestart { get; private set; }
    public static bool ExpectQuickSl { get; set; }
    public static bool IsAutoReconnecting { get; private set; }
    public static bool IsSingleAbandonRestart { get; private set; }

    public static ulong HostNetId { get; private set; }
    public static string LastHostIp { get; private set; } = "";
    public static ushort LastHostPort { get; private set; }
    public static ulong LastHostSteamId { get; private set; }

    public static bool IsQuickSlWindow => ExpectQuickSl || HostPendingQuickSl || IsAutoQuickSlHost || IsAutoReconnecting || IsSingleAbandonRestart;

    public static bool IsSteamHostRoom =>
        RunManager.Instance?.NetService is NetHostGameService host && host.NetHost is SteamHost;

    public static bool IsSteamClientRoom =>
        RunManager.Instance?.NetService is NetClientGameService client && client.NetClient is SteamClient;

    public static bool IsSinglePlayerRun =>
        RunManager.Instance?.NetService is NetSingleplayerGameService &&
        RunManager.Instance?.DebugOnlyGetState() != null;

    public static void RecordDirectEndpoint(string ip, ushort port)
    {
        LastHostIp = ip;
        LastHostPort = port;
    }

    public static void RecordConnectedHost(NetClientGameService netService)
    {
        if (netService.NetClient is SteamClient steamClient)
        {
            LastHostSteamId = steamClient.HostNetId;
        }
    }

    public static bool CanRequestQuickSl()
    {
        if (HostPendingQuickSl) return false;
        if (IsSinglePlayerRun) return true;
        return RunManager.Instance?.NetService is NetHostGameService { IsConnected: true };
    }

    public static void BroadcastSignal(QuickSlSignal signal)
    {
        var netService = RunManager.Instance?.NetService;
        if (netService == null) return;

        if (IsSteamHostRoom)
        {
            netService.SendMessage(new ReactionMessage
            {
                type = SignalReactionType,
                normalizedPosition = new Vector2(SignalX, signal == QuickSlSignal.RestartRun ? SignalYRestart : SignalYAbandon)
            });
        }
        else
        {
            DirectHost.ActiveDirectHost?.BroadcastModPacket(new QuickSlSignalPacket(signal));
        }
    }

    public static bool TryParseSignalReaction(ReactionMessage message, out QuickSlSignal signal)
    {
        signal = default;
        if (message.type != SignalReactionType) return false;

        var x = message.normalizedPosition.X;
        var y = message.normalizedPosition.Y;
        if (x is < 2.4f or > 2.6f) return false;

        if (y is >= 2.4f and <= 2.6f) signal = QuickSlSignal.RestartRun;
        else if (y is >= 1.4f and <= 1.6f) signal = QuickSlSignal.AbandonRun;
        else return false;
        return true;
    }

    public static void OnQuickSlSignal(QuickSlSignal signal)
    {
        if (signal != QuickSlSignal.RestartRun && signal != QuickSlSignal.AbandonRun) return;

        ExpectQuickSl = true;
        IsAbandonRestart = signal == QuickSlSignal.AbandonRun;
        Log.Info($"[DirectConnectIP] 收到房主快速重开信号: {(IsAbandonRestart ? "放弃并重开" : "从存档重开")}，断开后将自动重连");
    }

    public static void RequestQuickSl()
    {
        if (!CanRequestQuickSl()) return;
        BeginHostFlow(abandonRestart: false);
        BroadcastSignal(QuickSlSignal.RestartRun);
        ScheduleHostQuit();
    }

    public static void RequestAbandonRestart()
    {
        if (!CanRequestQuickSl()) return;

        var state = RunManager.Instance.DebugOnlyGetState();
        _pendingGameMode = state?.GameMode ?? GameMode.Standard;
        _pendingIsCustom = state?.IsCustomGame ?? false;
        _pendingPlayerCount = state?.Players.Count ?? 1;
        BeginHostFlow(abandonRestart: true);
        BroadcastSignal(QuickSlSignal.AbandonRun);
        ScheduleHostQuit();
    }

    private static void BeginHostFlow(bool abandonRestart)
    {
        var netService = RunManager.Instance.NetService;
        HostPendingQuickSl = true;
        IsAutoQuickSlHost = true;
        IsHostAutoReadyPending = !abandonRestart;
        HostNetId = netService.NetId;
        IsAbandonRestart = abandonRestart;
        Log.Info($"[DirectConnectIP] 快速重开启动: {(abandonRestart ? "放弃并重开" : "从存档重开")}, host netId={HostNetId}");
    }

    private static void ScheduleHostQuit()
    {
        var delayMs = Math.Max(0, ModEntry.Config.QuickSlSignalDelayMs);
        TaskHelper.RunSafely(DelayedQuitRunAsync(delayMs));
    }

    private static async Task DelayedQuitRunAsync(int delayMs)
    {
        try
        {
            await Task.Delay(delayMs);
            if (IsAbandonRestart)
            {
                RunManager.Instance?.Abandon();
                return;
            }

            RunManager.Instance?.NetService?.Disconnect(NetError.Quit, false);
            var game = NGame.Instance;
            if (game != null)
            {
                await game.ReturnToMainMenuAfterRun();
            }
        }
        catch (Exception ex)
        {
            Log.Error($"[DirectConnectIP] 快速重开退出对局失败: {ex}");
            HostPendingQuickSl = false;
            IsAutoQuickSlHost = false;
        }
    }

    public static async Task AutoRehostAsync()
    {
        if (!IsAutoQuickSlHost) return;
        IsAutoQuickSlHost = false;
        HostPendingQuickSl = false;

        try
        {
            await Task.Delay(Math.Max(0, ModEntry.Config.QuickSlRehostDelayMs));
            if (IsAbandonRestart)
            {
                await RehostFreshAsync();
                return;
            }

            var saveResult = SaveManager.Instance?.LoadAndCanonicalizeMultiplayerRunSave(HostNetId);
            if (saveResult is not { Status: ReadSaveStatus.Success, SaveData: not null })
            {
                Log.Error($"[DirectConnectIP] 快速重开失败: 无法读取多人存档 (Status={saveResult?.Status})");
                IsHostAutoReadyPending = false;
                return;
            }

            var run = saveResult.SaveData;
            Log.Info($"[DirectConnectIP] 快速重开: 已读取存档, 玩家数={run.Players.Count}");
            var netService = await StartHostForCurrentRoomAsync();
            if (netService == null)
            {
                IsHostAutoReadyPending = false;
                return;
            }

            var stack = await WaitForMainMenuStackAsync();
            if (stack == null)
            {
                Log.Error("[DirectConnectIP] 快速重开失败: 找不到主菜单 SubmenuStack");
                IsHostAutoReadyPending = false;
            }
            else
            {
                ServerLauncher.NavigateToLoadScreen(stack, netService, run);
            }
        }
        catch (Exception ex)
        {
            Log.Error($"[DirectConnectIP] 快速重开自动建房失败: {ex}");
            IsHostAutoReadyPending = false;
        }
    }

    private static async Task RehostFreshAsync()
    {
        var netService = await StartHostForCurrentRoomAsync();
        if (netService == null) return;

        var stack = await WaitForMainMenuStackAsync();
        if (stack == null)
        {
            Log.Error("[DirectConnectIP] 快速重开失败: 找不到主菜单 SubmenuStack");
        }
        else
        {
            ServerLauncher.NavigateToHostScreen(_pendingGameMode, stack, netService, _pendingIsCustom);
        }
    }

    private static async Task<NetHostGameService?> StartHostForCurrentRoomAsync()
    {
        var netService = new NetHostGameService(PeerVersionInfo.LocalDefault());
        var error = IsSteamHostRoom
            ? await netService.StartSteamHost(4)
            : ServerLauncher.StartDirectHost(netService, ServerLauncher.DirectDefaultPort);
        if (error.HasValue)
        {
            ServerLauncher.ShowError(error.Value);
            return null;
        }
        return netService;
    }

    private static async Task<NSubmenuStack?> WaitForMainMenuStackAsync()
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 5000)
        {
            var stack = NGame.Instance?.MainMenu?.SubmenuStack;
            if (stack != null && stack.IsInsideTree())
            {
                return stack;
            }
            await Task.Delay(100);
        }
        return null;
    }

    public static void OnLocalPlayerDisconnected()
    {
        if (!ExpectQuickSl || IsAutoReconnecting) return;
        if (!IsSteamClientRoom && string.IsNullOrEmpty(LastHostIp)) return;

        _reconnectViaSteam = IsSteamClientRoom;
        IsAutoReconnecting = true;
        Log.Info($"[DirectConnectIP] 快速重开: 客机已断开，{ModEntry.Config.QuickSlClientReconnectDelayMs}ms 后自动重连" +
                 (_reconnectViaSteam ? $" (Steam host={LastHostSteamId})" : $" {LastHostIp}:{LastHostPort}"));
        TaskHelper.RunSafely(AutoReconnectAsync());
    }

    public static void AbortAutoReconnect()
    {
        ExpectQuickSl = false;
        Log.Warn("[DirectConnectIP] 快速重开自动重连失败，已中止");
    }

    private static async Task AutoReconnectAsync()
    {
        try
        {
            await Task.Delay(Math.Max(0, ModEntry.Config.QuickSlClientReconnectDelayMs));
            await WaitForMainMenuAsync();
            if (_reconnectViaSteam)
            {
                await ReconnectViaSteamAsync();
                return;
            }

            var initializer = new DirectClientConnectionInitializer(LastHostIp, LastHostPort, ModEntry.Config.LocalPlayerId);
            await ConnectionService.ConnectAsync(initializer);
        }
        catch (Exception ex)
        {
            Log.Error($"[DirectConnectIP] 快速重开自动重连异常: {ex}");
        }
        finally
        {
            IsAutoReconnecting = false;
        }
    }

    private static async Task ReconnectViaSteamAsync()
    {
        var hostSteamId = LastHostSteamId;
        if (hostSteamId == 0) return;

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var initializer = SteamClientConnectionInitializer.FromPlayer(hostSteamId);
            await ConnectionService.ConnectAsync(initializer);
            if (!ExpectQuickSl) break;

            if (attempt < 9)
            {
                Log.Info($"[DirectConnectIP] 快速重开: Steam 重连第 {attempt + 1} 次失败，1s 后重试");
                await Task.Delay(1000);
            }
        }
    }

    private static async Task WaitForMainMenuAsync()
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 8000)
        {
            if (NGame.Instance?.MainMenu != null) break;
            await Task.Delay(100);
        }
    }

    public static void RequestSingleQuickSl()
    {
        if (IsSinglePlayerRun)
        {
            TaskHelper.RunSafely(ReloadSinglePlayerRunAsync());
        }
    }

    private static async Task ReloadSinglePlayerRunAsync()
    {
        try
        {
            var saveResult = SaveManager.Instance?.LoadRunSave();
            if (saveResult is not { Status: ReadSaveStatus.Success, SaveData: not null })
            {
                Log.Warn("[DirectConnectIP] 快速重开失败: 没有可用的单人存档");
                return;
            }

            var run = saveResult.SaveData;
            var runState = RunState.FromSerializable(run);
            RunManager.Instance.CleanUp(false);
            await RunManager.Instance.SetUpSavedSingleplayer(runState, run);
            var game = NGame.Instance;
            if (game == null)
            {
                Log.Warn("[DirectConnectIP] 单人快速重开失败: 无法获取 NGame 实例");
                return;
            }
            await game.LoadRun(runState, run.PreFinishedRoom);
            Log.Info("[DirectConnectIP] 单人快速重开: 已从存档点重开");
        }
        catch (Exception ex)
        {
            Log.Error($"[DirectConnectIP] 单人快速重开失败: {ex}");
        }
    }

    public static void RequestSingleAbandonRestart()
    {
        if (!IsSinglePlayerRun) return;
        IsSingleAbandonRestart = true;
        TaskHelper.RunSafely(SingleAbandonRestartAsync());
    }

    private static async Task SingleAbandonRestartAsync()
    {
        try
        {
            RunManager.Instance?.Abandon();
            await WaitForMainMenuStackAsync();

            var stack = NGame.Instance?.MainMenu?.SubmenuStack;
            if (stack == null || !GodotObject.IsInstanceValid(stack))
            {
                Log.Warn("[DirectConnectIP] 放弃并重开失败: 找不到主菜单");
                IsSingleAbandonRestart = false;
                return;
            }

            var screen = stack.GetSubmenuType<NCharacterSelectScreen>();
            screen.InitializeSingleplayer();
            stack.Push(screen);
            IsSingleAbandonRestart = false;
            Log.Info("[DirectConnectIP] 单人模式: 已放弃对局，进入角色选择");
        }
        catch (Exception ex)
        {
            Log.Error($"[DirectConnectIP] 单人放弃并重开失败: {ex}");
            IsSingleAbandonRestart = false;
        }
    }

    public static async Task SkipGameOverScreenAsync(Node screen)
    {
        await Task.Delay(800);
        if (!GodotObject.IsInstanceValid(screen)) return;

        try
        {
            var transition = FindPrivateMethod(screen.GetType(), "TransitionOutToMainMenu");
            if (transition != null)
            {
                if (transition.Invoke(screen, null) is Task task)
                {
                    await task;
                }
            }
            else
            {
                FindPrivateMethod(screen.GetType(), "ReturnToMainMenu")?.Invoke(screen, null);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("[DirectConnectIP] 跳过结算界面失败: " + ex.Message);
        }
    }

    private static MethodInfo? FindPrivateMethod(Type type, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var method = t.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method != null) return method;
        }
        return null;
    }

    public static async Task AutoReadyAsync(Control screen)
    {
        if (IsAbandonRestart)
        {
            await Task.Delay(Math.Max(0, ModEntry.Config.QuickSlAutoReadyClientMs));
            if (GodotObject.IsInstanceValid(screen))
            {
                if (IsAutoQuickSlHost) IsAutoQuickSlHost = false;
                else ExpectQuickSl = false;
                Log.Info("[DirectConnectIP] 快速重开: 放弃并重开已进入新大厅，等待玩家自行选择角色");
            }
            return;
        }

        var isHostSide = IsAutoQuickSlHost || IsHostAutoReadyPending;
        var delay = isHostSide ? ModEntry.Config.QuickSlAutoReadyHostMs : ModEntry.Config.QuickSlAutoReadyClientMs;
        await Task.Delay(Math.Max(0, delay));
        if (!GodotObject.IsInstanceValid(screen)) return;

        if (isHostSide)
        {
            if (screen is NMultiplayerLoadGameScreen hostLoadScreen)
            {
                CheckHostAutoReady(hostLoadScreen);
            }
            else if (screen is NCharacterSelectScreen charSelectScreen)
            {
                await WaitForAllPlayersThenReadyAsync(charSelectScreen);
            }
            return;
        }

        if (!ExpectQuickSl) return;

        if (screen is NMultiplayerLoadGameScreen loadScreen)
        {
            var lobby = await WaitForLoadRunLobbyAsync(loadScreen);
            if (lobby == null) return;

            var localId = RunManager.Instance?.NetService?.NetId ?? 0;
            if (lobby.IsPlayerReady(localId))
            {
                ExpectQuickSl = false;
                return;
            }
            ExpectQuickSl = false;
            lobby.SetReady(true);
            Log.Info("[DirectConnectIP] 快速重开: 客机已在读档大厅自动就绪");
        }
        else if (screen is NCharacterSelectScreen charSelectScreen)
        {
            var lobby = await WaitForStartRunLobbyAsync(charSelectScreen);
            if (lobby == null) return;

            if (lobby.LocalPlayer.isReady)
            {
                ExpectQuickSl = false;
                return;
            }
            ExpectQuickSl = false;
            lobby.SetReady(true);
            Log.Info("[DirectConnectIP] 快速重开: 客机已在选人大厅自动就绪");
        }
    }

    public static void CheckHostAutoReady(NMultiplayerLoadGameScreen screen)
    {
        if (!IsAutoQuickSlHost && !IsHostAutoReadyPending) return;

        var lobby = GetLoadRunLobby(screen);
        if (lobby == null) return;

        var connectedCount = lobby.PlayerIds.Count();
        var expectedCount = lobby.Run?.Players.Count ?? 0;
        if (connectedCount < expectedCount) return;

        var localId = RunManager.Instance?.NetService?.NetId ?? HostNetId;
        if (lobby.IsPlayerReady(localId)) return;

        IsHostAutoReadyPending = false;
        Log.Info($"[DirectConnectIP] 快速重开: 全部 {connectedCount}/{expectedCount} 名玩家已重连，房主自动就绪");
        lobby.SetReady(true);
    }

    private static async Task WaitForAllPlayersThenReadyAsync(NCharacterSelectScreen screen)
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 90000)
        {
            if (!GodotObject.IsInstanceValid(screen)) return;

            var lobby = screen.Lobby;
            if (lobby != null && lobby.Players.Count >= _pendingPlayerCount)
            {
                if (!lobby.LocalPlayer.isReady)
                {
                    Log.Info($"[DirectConnectIP] 快速重开: 全部 {lobby.Players.Count} 名玩家已重连，房主在选人大厅自动就绪");
                    lobby.SetReady(true);
                }
                return;
            }
            await Task.Delay(300);
        }
        Log.Warn("[DirectConnectIP] 快速重开: 等待玩家重连超时，房主不再自动就绪");
    }

    private static async Task<LoadRunLobby?> WaitForLoadRunLobbyAsync(NMultiplayerLoadGameScreen screen)
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 4000)
        {
            var lobby = GetLoadRunLobby(screen);
            if (lobby != null) return lobby;
            await Task.Delay(150);
        }
        return null;
    }

    private static async Task<StartRunLobby?> WaitForStartRunLobbyAsync(NCharacterSelectScreen screen)
    {
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 4000)
        {
            var lobby = screen.Lobby;
            if (lobby != null) return lobby;
            await Task.Delay(150);
        }
        return null;
    }

    private static LoadRunLobby? GetLoadRunLobby(NMultiplayerLoadGameScreen screen)
    {
        try
        {
            return LoadScreenLobbyField?.GetValue(screen) as LoadRunLobby;
        }
        catch (Exception ex)
        {
            Log.Error("[DirectConnectIP] 获取 _runLobby 失败: " + ex.Message);
            return null;
        }
    }
}
