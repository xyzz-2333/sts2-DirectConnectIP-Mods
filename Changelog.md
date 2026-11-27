### v2.113.1 (2026-11-28)
* 修复创建/读取多人房间时，建房方式弹窗的 Steam / IP 按钮绘制为巨型卡片、相互重叠并遮挡其他控件的问题。改用弹窗内的标准按钮，保留键鼠、手柄焦点与点击音效；Steam 不可用时直接禁用对应按钮。
* 快速 SL 始终开启：移除模组设置中的开关及其配置读写，旧配置中的 `EnableQuickSl=false` 不再生效。单人及联机房主仍按对局状态显示“快速重开”和“放弃并重开”，联机客机自动响应房主的重开信号。
* 同步此前本地 v2.111.0 / v2.111.1 / v2.113.0 的功能、兼容性修复和更新记录到本 fork，保留原作者署名。
* 验证：Release 构建 0 警告/错误，44 个 Harmony 目标通过；中英文弹窗在 720p、1080p、1440p 下布局及导航检查通过。范围和限制见 [验证记录](docs/validation-2.113.1.md)。

### v2.113.0 (local compatibility repair, 2026-11-14)
* Target: Slay the Spire 2 v0.113.0, commit 16ac0fe3.
* Implement the new connection initializer Platform/GetHostId members and NetHost.DisconnectClient signature.
* Migrate JoinFlow construction/Begin calls; route custom lobbies through isCustom/IsCustomGame, and support Blitz/Dread screens.
* Preserve custom mode when restarting, and use the authoritative custom flag when loading saves.
* Migrate offline card selection to the per-player RunManager.CardSelectorStack.
* Migrate submenu localization and the SubmenuPortrait icon node; synchronize DLL/JSON/PCK versions.
* Verified: Release build (0 warnings/errors), 44 Harmony targets, native Godot initialization, loopback ENet handshake, reliable packets in both directions, kick and cancellation.
* Full two-computer gameplay, running-run rejoin and offline takeover remain unverified.

### v2.111.1 (local compatibility repair, 2026-11-02)
* Based on Gaomengkai standalone v2.111.0 (v0.111 API migration).
* Preserve transport errors via ClientConnectionFailedException (following upstream PR #12).
* Propagate cancellation in both ENet connect and handshake waits instead of returning apparent success.
* Local build and managed checks only; two-client gameplay remains unverified.

### v2.111.0
* 新增“快速重开”功能（移植自社区分支）：暂停菜单新增“快速重开”和“放弃并重开”按钮。房主点击后全员自动退出、自动重新建房/读档、客机自动重连并自动就绪；单人模式同样支持从存档点重开和放弃重开。Steam 房间通过表情信号同步，直连房间走模组数据包通道。此版本可在“模组设置”中开关（v2.113.1 起始终开启）。
* Updated DirectConnectIP for Slay the Spire 2 v0.111.0, including the new `PeerVersionInfo` handshake on host/client services, the single-argument `JoinFlow`, and the lobby player model changes (`RunLobbyPlayer`/`LoadRunLobbyPlayer` replacing raw connected-ID sets).
* Reconnected and rejoined player messages now carry full lobby player objects; offline takeover tracking reads the player ID from the new message shape.
* Combat "ready to begin enemy turn" tracking moved from `CombatManager` to the per-turn `CombatTurnState`; offline takeover now reads the ready set from the live turn state.

### v1.3.3
* Updated DirectConnectIP for Slay the Spire 2 v0.108, including the core direct-connect flow, the new `JoinFlow` and `IClientConnectionInitializer` APIs, run reconnection, and act transition vote changes.
* Restored offline takeover support on v0.108. Offline players now follow route selections, fall back through chest/relic rewards, participate in act transitions, and continue to be handled by the built-in Waku AI during combat.
* Fixed event-room desynchronization by having the host submit solo event choices and cooperative event votes on behalf of offline players, keeping remaining online clients aligned.
* Fixed loaded-run lobbies such as `A1 B1 C0`, where the host could enter the run while another online client stayed on the waiting screen. Missing players are now removed from the run sync wait list during save loading and takeover starts immediately.
* Improved offline-player detection and delayed retry handling to avoid takeover starting too early during disconnects, save loading, and room transitions.

### v1.3.2
* 修复全员在线时，丢牌/选择类同步流程可能被离线托管误判为幽灵玩家并提前代答，导致多人数据不同步的问题。
* 离线托管现在只会在记录到明确断线后触发，不再因为官方在线/广播就绪列表的短暂变化而接管玩家。
* 旧版输入状态兜底补丁改为按游戏方法存在性手动应用，避免新版游戏启动时继续抛出 `PeerInputStateGhostPatch` 目标方法不存在的补丁报错。

### v1.3.1
* 修复新版游戏中 `PeerInputSynchronizer.ForceGetStateForPlayer` 被移除后，旧输入状态兜底补丁启动时报错的问题。
* 更新 README、README_CN 与模组元数据版本号到 1.3.1。

### v1.3.0
* 适配新版游戏依赖，更新构建引用到 `lib/0105`，并同步生成 `DirectConnectIP.json`、`mod_manifest.json` 与打包产物版本号。
* 修复离线托管场景下玩家网络波动后可能出现的数据不同步问题。托管推进过状态后，重连玩家会通过房主权威快照恢复到当前游戏状态，避免旧状态客户端继续参与导致对局中断。
* 优化离线托管断线判定与重连保护，减少网络短时波动、ENet 连接状态变化导致的异常托管和同步风险。
* 修复新版游戏中 `PeerInputSynchronizer.ForceGetStateForPlayer` 被移除后，旧输入状态兜底补丁启动时报错的问题。
* 新增“模组设置”界面，支持配置玩家名称、玩家 ID，以及需要重启游戏生效的“离线托管模式”和“兼容社区移动端移植版”。
* 新增版本文件与 manifest 模板，编译和打包时自动同步模组版本，降低发布时版本号遗漏或不一致的风险。

### v1.2.7
* 修复了在安装模组的情况下，如果使用Steam联机会导致多人数据不同步的问题

### v1.2.6
* 修复了鼠标光标、绘画以及发送表情时无法显示的问题

### v1.2.5

* 宝箱房黑屏修复：彻底解决了联机进入宝箱房间时，大概率出现的画面全黑、死机或报错退出的问题。
* UI加载时序重构：解决了直连加载速度过快导致官方UI没等到网络包就提前渲染而引发崩溃的底层缺陷。现在全员瞬间切入新房间也如丝般顺滑。
* 断线防崩保护升级：修复了客机中途意外掉线或退出时，房主进入宝箱房等特定场景会触发连环崩溃的恶性Bug。
* 全局数据预热机制：新增了底层网络状态预热系统，在保持极致直连速度的前提下，提前为游戏各项系统铺垫好安全兜底数据，大幅提升联机整体稳定性。
 
### v1.2.4

* 性能优化：战斗更流畅，基本不会再遇到突然掉帧或卡顿的情况。
* 网络底层重构：大幅提升模组生态兼容性。现在与其他联机模组一起使用时，可以实现数据隔离。
* 联机防崩溃保护：遇到极端网络波动、严重丢包，或者房主与客机使用了不同版本的模组，游戏能自动过滤错误数据，防止大厅连环崩溃。
* 离线托管更聪明：瓦库AI现在会正确使用护盾和自身增益牌，不再只会无脑攻击了。
* 修复出牌卡死：网络不佳时，AI也不会再重复出牌把战斗卡住，打牌过程更加顺畅。
* 稳定性提升：修复了快速切换场景（如下一章、进入宝箱房间）时极小概率出现的画面冻结和报错问题。

### v1.2.3

* 修复了单人模式情况下卡牌交互会被瓦库接管的问题。

### v1.2.2

#### 新功能 (New Features)

* 全新联机优化：全场景智能离线接管 (Offline Takeover)
  当联机队友意外掉线、暂离，或是你使用单机多控时，游戏再也不会因为等待响应而死锁卡关。系统将瞬间无缝接管离线（幽灵）玩家，提供全方位的自动化托管服务：
    * 并发式自动战斗：离线玩家会在出牌阶段由瓦库AI接管，与在线玩家同时并发打牌，牌打光后自动结束回合。
    * 自动地图投票：在章节跳转和节点选择时，离线玩家会自动跟随队伍的多数票或队长的选择，绝不拖慢推图节奏。
    * 全自动事件与奖励交互：完美兼容所有的随机事件弹窗、遗物宝箱分配，包括强制选牌事件的死锁问题。
    * 断线急救保护：即使玩家在战斗回合进行到一半时突然断开连接，底层的急救护盾也会瞬间触发，强行结算当前状态，确保对局永不卡死。

### v1.2.1
* 修复了游戏版本更新后[v0.100]宝箱出现卡死的问题，现在无论是新版本还是旧版本，它都能使用

### v1.1.4
* 修复联机状态下可能出现数据不同步的问题
* 为离线托管、以及非官方移植版提供了配置接口
