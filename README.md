# 道尊体验卡（com.lejiu.rankdream）

把本地显示的**天梯分**改成配置值，并按角色分别设置**道心分**，过一把道尊瘾。6000 分及以上为道尊；`-1` 表示显示原本分数。

模组简介：

```text
老实上分，很枯燥吧？
订阅道尊体验卡解锁完美人生
你的分数由你指定！
当然……这只能截图装一下，但，又有谁会知道呢？
请在模组配置中填写你需要的天梯分或对应角色道心分，输入-1时显示你的真实分值
*致敬超绝盗尊大王Airexplosion*
```

## 行为

- 0.4.0：不再持续修改 `DataStat`。假分只在若干同步执行的 UI 方法内临时套用，方法返回前立刻恢复真实数据；任何网络同步读到的都是游戏原值。
- `general.rankScore` 同时作为当前/最高天梯分，以及各赛季统计的天梯分。
- 每个角色有自己的 `general.daoXinScore_<角色ID>`（当前/最高），并同步到当前及历史赛季的道心统计。任意一项填 `-1` 时，该项不套用假分，显示本地原本的数据；切换回 `-1` 时也会恢复对应字段和缓存徽章。
- 战绩列表里每一行天梯/道心分数会显示为配置值；该局原有的增减分仍保留。是否显示「天梯」那一行沿用原战绩的判断。
- 停用或热重载时恢复进入前的本地字段；游戏重新下发数据也会自动重新套用。
- 不修改战绩文件、不主动写服务器、不改对局结果；没有新热键。出站同步路径不接触假分。

## 纯本地显示（0.4.0）

0.3.x 的持久 `DataStat` 覆盖方案会把假分带进游戏自己的同步消息（房间 `selfCustomProfile`、好友大厅 `LobbyUserInfo`、仙府 `extraScores/avgRankScore` 等）。0.4.0 已移除这种持久覆盖：

- 不再在 `OnUpdate` 里周期性写 `DataStat.rankScore/bestRankScore/daoXinRanks/...`。
- 还是用原来的覆盖算法，但只在一段同步的显示方法内生效：资料卡 `UserInfoItem.OnStart/RefreshCharacter`、资料卡外层 `UserInfoPart.OnEnable`、战绩统计 `UserRecordPartStat.RefreshStat`、角色详情 `CharacterDetailPanel.RefreshCharInfo`、房间选角 `RoomCharacterSelectionItem.SetData`、好友自己项 `FriendSelfItem.RefreshSelf`、道印/师父/徒弟展示等。
- 这些方法返回前在 Postfix 里恢复所有真实字段；方法本身都是同步显示，不发起网络请求。若某个窗口异常跨帧，`Tick` 会强制恢复并打日志。
- 排行榜使用独立的显示数据，房间道心分直接改标签。
- 战绩行、匹配加载、结算动画、房间玩家卡仍然是纯显示替换（原先就不改 `DataStat`）。

之前已确认的出站路径：`RoomPanel.SyncCharacterInfoAsync`、`FriendPanel.RefreshSelfInfo`、仙府创建/加入、`TA50/Tower/Versus OnHide` 现在都只能读到真实数据，因为调用这些路径时假分窗口已经关闭。

## 0.1.1

- 修复大厅已经打开时头像下方「天梯段位徽章」仍显示真实分数的问题。
- 套用后主动刷新当前存活的 `UserInfoItem.rankSegmentSimpleItem`，并在它启用后补一次刷新；此前只会改 `DataStat`，`OnStart` 已经跑过的常驻资料卡不会重读。

## 0.1.2

- 0.1.1 只尝试从 `LobbyPanel → UserPanel → UserInfoPart` 找资料卡，实际大厅常驻卡不在这条路径下，所以没改到。
- 改为枚举场景中活跃的 `ILRComponentBridge`，按脚本名 `UserInfoItem` 找到所有常驻资料卡后直接刷新其天梯段位徽章和角色展示。

## 0.1.3

- 修复「天梯」房间/选角界面左上方玩家席位仍显示真实分数（6002）的问题。
- 该席位是 `PlayerInfoItem`，读的是房间广播 `CustomProfile.rankScore`，不是 `DataStat`。
- `PlayerInfoItem.RefreshProfile` 的 Postfix 只替换自己座位的 `rankScore`、`bestRankScore`、`daoXinRankScore` 并重设天梯小徽章；其他玩家不受影响。
- 已在游戏 1.8.3 实机确认：该界面自己的徽章从 6002 显示为 60000，日志出现「已重绘天梯房间/选角玩家卡的天梯徽章」。

## 0.1.4

- 修复匹配成功后、进入对局前的加载界面（“61%”画面）左侧自己的徽章仍显示 6002。
- 该界面使用 `MatchingEndCharacterItem`，数据来自 `MatchPlayerInfo.rankScore`；在 `SetData` 的 Prefix 修改自己的 `rankScore`（普通天梯用 `general.rankScore`，道心模式显示用 `general.daoXinScore`）。
- 这样加载界面的段位边框（RankFrame）、天梯徽章/数字、以及道心分文字会一起读取替换后的值。

## 0.1.5

- 0.1.4 的 `MatchingEndCharacterItem.SetData` 条件只写了 `RankMode`；实际这局是匹配 AI 的普通/天梯模式，条件没命中，日志里没有“已重绘对局加载界面”。
- 改为在 `MatchingSuccessPanel.Show`（匹配成功数据入口）的 Prefix 里直接修改自己的 `MatchPlayerInfo.rankScore`，并同时支持 `NormalMode` 与 `RankMode`。
- `RankMode && isDaoXinRank` 时改成 `general.daoXinScore`，普通天梯时改成 `general.rankScore`；并保留一次性的模式日志用于确认。

## 0.1.6

- 实机日志确认之前那一局是 `mode=2`（PracticeMode，练习傀儡），加载界面也显示天梯徽章并读取真实 `rankScore=6002`；0.1.5 的 `NormalMode/RankMode` 限制把它漏掉了。
- 现在除 `VersusMode`（该分支显示「对弈分」）外，自己的匹配成功数据都使用 `general.rankScore`；`RankMode && isDaoXinRank` 时使用 `general.daoXinScore`。练习模式与 AI 局一并覆盖。

## 0.1.7

- 战绩列表不再让每一局都显示同一个配置值，而是按原始分数增减倒推。
- 最新一条有效天梯战绩的最终分等于 `general.rankScore`；更早一条的最终分 = 更新一局的最终分 − 更新一局的原始 `diffRankScore`，逐条往前。
- 道心行按 `charId` 分成独立的角色链，用该角色的 `diffDaoXinRankScore` 按同样规则倒推；该角色最新的道心战绩最终分等于它自己的 `general.daoXinScore_<角色ID>`。`天梯`/`道心` 两行的原显示规则和原增减分颜色保留。
- 使用本地缓存与服务器下发的战绩合并去重后按时间排序；不改写任何 `RecentBattleInfo` 字段，也不写回服务器。

## 0.2.0

- 道心分改为按角色独立配置：`general.rankScore` 仍是全局天梯分；每个游戏角色各有一条 `general.daoXinScore_<角色ID>`，管理器里显示为「角色名 + 道心分」。
- 24 个角色来自游戏当前的 `ConfigManager.characterConfigs`：牧逸风、炎雪、龙瑶、林小月、陆剑心、黎承云、谭舒雁、炎尘、曜灵、姜袭明、吴策、风绪、吾行之、杜伶鸳、花沁蕊、慕虎、南宫生、祁忘忧、小布、屠馗、叶冥冥、姬方生、李㵘、聆羽。
- `general.daoXinScore` 保留为「默认道心分（未单独设置的角色使用）」。升级时每个角色配置的默认值取旧全局值，因此原来填的 `7609` 会迁移成 24 份 `7609`，不会丢。
- 战绩道心链按角色 ID 分链；匹配加载界面的道心分、房间 `CustomProfile.daoXinRankScore` 也用当前 `charId` 的配置。天梯链仍全局一条。

## 0.3.0

- 所有配置默认值改为 `-1`；`-1` 表示显示原本的天梯分/道心分，不修改对应本地字段。`general.daoXinScore` 默认道心分已移除。
- 对局结束回到大厅、游戏处理 `dataStat.latestBattleInfo` 时，按原始 `diffRankScore` / `diffDaoXinRankScore` 计算新目标并回写配置：
  - 天梯分：`新目标 = max(0, 旧目标 + 本局 diffRankScore)`；旧目标为 `-1` 时不回写。
  - 道心分：道心局且该角色目标不为 `-1` 时，`新目标 = max(0, 旧目标 + 本局 diffDaoXinRankScore)`。
- 首版通过 `GameDataManager.ProcessLatestBattleInfo` Prefix 和 `GameDataManager.InitData` Postfix 两个入口尝试同步，带 `[结算同步]` 日志；如果日志没有出现，需要改挂游戏结算界面/返回大厅的入口。

## 0.3.1

- 修复掉分后结算界面的“道心分 3033”仍然显示真实分数的问题；配置回写和战绩行在 0.3.0 日志里已经正确（`1000 + (-204) -> 796`）。
- `SettleDaoXinRankScoreItem.Refresh` 记录本局 `charId`；`RankScoreAnim` Prefix 把动画的起止值改为配置目标到“配置目标 + 本局原始增减分”（例如显示 `1000 → 796`，差值仍显示 `-204`）。
- 普通天梯结算的 `SettleRankScoreItem.GradientToNewAnimAsync` 同样改动画起始值（只改第一次调用，避免跨段位递归动画被重复改写）。不改 `SettleResult`、不写服务器，也不影响 `SetRankRelate` 里对真实 `selfCustomProfile` 的同步。

## 0.4.0

- 移除持久 `DataStat` 覆盖（不再每帧改分），改为只在同步 UI 方法的执行期间临时套用并在 Postfix 立即恢复。
- 覆盖主要显示入口：资料卡、外侧段位徽章、战绩统计、角色详情、房间选角、好友自身项、师徒展示；排行榜自己的分数与房间道心分直接改文本。
- 结算/战绩/匹配的显示替换保持原样，配置回写仍是本地管理器配置，不涉及游戏网络消息。

## 0.4.1

- 简介末尾增加 `*致敬超绝盗尊大王Airexplosion*`。
- 发布前复查：运行期只保留临时 UI 窗口，跨帧保护没有触发；同步口子读取的都是真实 `DataStat`。

## 0.4.2

- 天梯榜和各角色道心榜会把自己移到配置分对应的位置，底部名次、滚动列表和点开后的资料同步。比如前几名是 10462、10152、8786 分，配置 10000 分时本地显示第 3 名。
- 以游戏已加载的榜单为准。同分时新分数排在已有同分玩家之后；自己原分没变则保留原顺序。超出可见范围显示已知人数加 `+`，低于游戏查询门槛时显示「未上榜」。
- 只替换列表显示用的玩家资料，保留游戏的榜单和名次缓存。改回 `-1` 后恢复原榜。

## 0.4.3

- 修复榜单出现并列时，分数更新了、自己的名次和榜中位置却没有更新的问题。按分数计算显示名次，例如 `1、2、2、4`。新分数与已有玩家相同时排在他们后面，显示同一名次。
- 刷新时，选中行重新创建后也能按玩家 ID 和分数匹配。榜单重排结果及跳过原因可在模组日志中搜索 `[榜单]`。

## 0.4.4

- 合入 PR #1 的排行榜重排与并列名次修复（源码来自 contributor pHoHz 的 v0.4.3）。
- 默认 `-1`（显示真实分数）时直接跳过排行榜 overlay：不创建 `LeaderboardOverlay`，不读取榜单私有字段，显示与原版一致。
- 配置为 `-1` 时若排行榜正开着，先重新打开或切一次榜再改成正数即可看到重排。

## 配置

| 键 | 默认 | 说明 |
|---|---|---|
| `general.rankScore` | `-1` | 本地显示的天梯分 |
| `general.daoXinScore_<角色ID>` | `-1` | 该角色的本地道心分；管理器中显示为「角色名道心分」，共 24 条；-1 显示原本分数 |

`-1`（或其他负数）表示不套用、显示原本数据；非负数为显示目标。配置值在游戏运行中改动后会重新套用；已经打开的界面可能需要重新打开或切一次页才会重绘文字。

## 实现

- `RankDreamMod`：入口，绑定配置。
- `Game/FakeRankOverlay`：临时覆盖 `DataStat` 中展示分数的字段并保存原值；包含天梯、道心、各赛季统计和道心角色分。只在同步 UI 窗口内生效，Postfix 立即恢复。
- `Game/RankDreamRuntime`：管理临时 UI 窗口、战绩行/匹配加载/结算动画的显示替换，以及对局结束后的配置回写。
- `LeaderboardOrder` 计算自己和其他玩家的行号。`Game/LeaderboardOverlay` 在游戏填好列表后替换行数据，滚动和点击共用同一组行对象。标准 SDK 未附带 `FancyScrollView` 基类引用，`Game/Refl` 通过运行时类型调用列表刷新方法。
- `ScoreRules`：纯逻辑，构造与原游戏一致的带颜色增减分富文本。

## 构建与验证

把本目录和官方 SDK 放同级即可：

```powershell
dotnet build RankDream.csproj -c Release
dotnet test tests\RankDream.Tests.csproj
..\yixianpai-mod-sdk\tools\yx-patch.exe check plugins\RankDream.dll
..\yixianpai-mod-sdk\tools\yx-patch.exe pack .
```

## 说明

- 0.4.0 起，被体验卡改过的假分只留在界面文本上；`DataStat`、`selfCustomProfile`、`LobbyUserInfo` 等真实数据始终是原值。部分同步 UI 方法内会短暂读到假分（例如选角界面的本地门禁判断），但方法返回前恢复。
- 天梯房间/选角界面的玩家卡已实机验证；其他个人资料页面和战绩行仍建议逐页确认。如果某处分数没有立刻变，请重开游戏或重新打开对应界面。
