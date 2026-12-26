#if YX_GAME
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Proto;
using TMPro;
using UnityEngine;
using Yx.ModSdk;
using Yx.Shared;

namespace YxRankDream.Game
{
    internal sealed class RankDreamRuntime
    {
        const float ApplyIntervalSeconds = 0.25f;

        readonly ModContext _ctx;
        readonly ConfigEntry<int> _rankScore;
        readonly Dictionary<int, ConfigEntry<int>> _daoXinScores;
        readonly FakeRankOverlay _overlay;
        bool _disposed;
        float _nextApply;
        int _lastLoggedRank = -1;
        string _lastDaoSignature = string.Empty;
        bool _refreshWidgets;
        bool _applying;
        bool _loggedWidgetRefresh;
        bool _loggedPlayerInfoRefresh;
        bool _loggedMatchingEndRefresh;
        bool _loggedMatchingModeProbe;
        bool _loggedRecordChain;
        LeaderboardOverlay _leaderboard;
        string _lastSyncedBattleKey = string.Empty;
        int _settleDaoCharId;
        bool _settleRankAnimPatched;
        int _uiFakeDepth;
        bool _uiFakeApplied;
        int _uiFakeFrame;

        public RankDreamRuntime(ModContext ctx, ConfigEntry<int> rankScore,
            Dictionary<int, ConfigEntry<int>> daoXinScores)
        {
            _ctx = ctx;
            _rankScore = rankScore;
            _daoXinScores = daoXinScores ?? new Dictionary<int, ConfigEntry<int>>();
            _overlay = new FakeRankOverlay(ctx);
        }

        public void Install()
        {
            // GameDataManager.InitData copies fresh server data into local stats.
            // Postfix after it so the lobby UI built from that data sees the overlay.
            TryHookPostfix("GameDataManager", "InitData", 0, OnGameDataInit, "GameDataManager.InitData");
            TryHookPrefix("GameDataManager", "ProcessLatestBattleInfo", 0, OnProcessLatestBattleInfoPrefix, "GameDataManager.ProcessLatestBattleInfo");
            TryHookPostfix("GameRecordRankItem", "SetData", 1, OnRecordRankPostfix, "GameRecordRankItem.SetData");
            TryHookPostfix("PlayerInfoItem", "RefreshProfile", 0, OnPlayerInfoProfilePostfix, "PlayerInfoItem.RefreshProfile");
            TryHookPrefix("MatchingEndCharacterItem", "SetData", 1, OnMatchingEndCharacterDataPrefix, "MatchingEndCharacterItem.SetData");
            TryHookPrefix("MatchingSuccessPanel", "Show", 1, OnMatchingSuccessShowPrefix, "MatchingSuccessPanel.Show");
            TryHookPrefix("SettleDaoXinRankScoreItem", "Refresh", 1, OnSettleDaoXinRefreshPrefix, "SettleDaoXinRankScoreItem.Refresh");
            TryHookPrefix("SettleDaoXinRankScoreItem", "RankScoreAnim", 3, OnSettleDaoXinAnimPrefix, "SettleDaoXinRankScoreItem.RankScoreAnim");
            TryHookPrefix("SettleRankScoreItem", "Refresh", 1, OnSettleRankRefreshPrefix, "SettleRankScoreItem.Refresh");
            TryHookPrefix("SettleRankScoreItem", "GradientToNewAnimAsync", 3, OnSettleRankAnimPrefix, "SettleRankScoreItem.GradientToNewAnimAsync");

            // Each of these is a synchronous, display-only method. Fake DataStat
            // exists only for the duration of one such call, then the real data
            // is restored before control returns to the game.
            TryHookPrefix("UserInfoPart", "OnEnable", 0, BeginUiFakeWindow, "UserInfoPart.OnEnable");
            TryHookPostfix("UserInfoPart", "OnEnable", 0, EndUiFakeWindow, "UserInfoPart.OnEnable");
            TryHookPrefix("UserInfoItem", "OnStart", 0, BeginUiFakeWindow, "UserInfoItem.OnStart");
            TryHookPostfix("UserInfoItem", "OnStart", 0, EndUiFakeWindow, "UserInfoItem.OnStart");
            TryHookPostfix("UserInfoItem", "OnEnable", 0, OnUserInfoItemEnabled, "UserInfoItem.OnEnable");
            TryHookPrefix("UserInfoItem", "RefreshCharacter", 0, BeginUiFakeWindow, "UserInfoItem.RefreshCharacter");
            TryHookPostfix("UserInfoItem", "RefreshCharacter", 0, EndUiFakeWindow, "UserInfoItem.RefreshCharacter");
            TryHookPrefix("UserRecordPartStat", "RefreshStat", 3, BeginUiFakeWindow, "UserRecordPartStat.RefreshStat");
            TryHookPostfix("UserRecordPartStat", "RefreshStat", 3, EndUiFakeWindow, "UserRecordPartStat.RefreshStat");
            TryHookPrefix("SimpleUserInfoItem", "OnStart", 0, BeginUiFakeWindow, "SimpleUserInfoItem.OnStart");
            TryHookPostfix("SimpleUserInfoItem", "OnStart", 0, EndUiFakeWindow, "SimpleUserInfoItem.OnStart");
            TryHookPrefix("FriendSelfItem", "RefreshSelf", 0, BeginUiFakeWindow, "FriendSelfItem.RefreshSelf");
            TryHookPostfix("FriendSelfItem", "RefreshSelf", 0, EndUiFakeWindow, "FriendSelfItem.RefreshSelf");
            TryHookPrefix("ChangeDaoYinPanel", "OnShow", 0, BeginUiFakeWindow, "ChangeDaoYinPanel.OnShow");
            TryHookPostfix("ChangeDaoYinPanel", "OnShow", 0, EndUiFakeWindow, "ChangeDaoYinPanel.OnShow");
            TryHookPrefix("CharacterDetailPanel", "RefreshCharInfo", 0, BeginUiFakeWindow, "CharacterDetailPanel.RefreshCharInfo");
            TryHookPostfix("CharacterDetailPanel", "RefreshCharInfo", 0, EndUiFakeWindow, "CharacterDetailPanel.RefreshCharInfo");
            TryHookPrefix("RoomCharacterSelectionItem", "SetData", 2, BeginUiFakeWindow, "RoomCharacterSelectionItem.SetData");
            TryHookPostfix("RoomCharacterSelectionItem", "SetData", 2, EndUiFakeWindow, "RoomCharacterSelectionItem.SetData");
            TryHookPrefix("ApprenticeAnnouncePanel", "Refresh", 0, BeginUiFakeWindow, "ApprenticeAnnouncePanel.Refresh");
            TryHookPostfix("ApprenticeAnnouncePanel", "Refresh", 0, EndUiFakeWindow, "ApprenticeAnnouncePanel.Refresh");
            TryHookPrefix("MentorAnnouncePanel", "Refresh", 0, BeginUiFakeWindow, "MentorAnnouncePanel.Refresh");
            TryHookPostfix("MentorAnnouncePanel", "Refresh", 0, EndUiFakeWindow, "MentorAnnouncePanel.Refresh");
            TryHookPostfix("DaoXinLeaderboardSelfItem", "Refresh", 2, OnLeaderboardSelfRefreshPostfix, "DaoXinLeaderboardSelfItem.Refresh");
            TryHookPrefix("LeaderboardPanel", "OnRankShowingInfoChanged", 1, OnRankSelection, "LeaderboardPanel.OnRankShowingInfoChanged");
            TryHookPrefix("LeaderboardPanel", "OnDaoXinShowingInfoChanged", 1, OnDaoXinSelection, "LeaderboardPanel.OnDaoXinShowingInfoChanged");
            TryHookPrefix("LeaderboardPanel", "OnHide", 0, OnLeaderboardHide, "LeaderboardPanel.OnHide");
            TryHookPostfix("RoomDaoXinPart", "Refresh", 1, OnRoomDaoXinRefreshPostfix, "RoomDaoXinPart.Refresh");

            _refreshWidgets = true;
            ApplyNow();
            _ctx.Log.Info(RankDreamMessages.LogPrefix + "已加载，天梯分显示 "
                + TargetText(GetRankTarget())
                + "，道心分按角色配置（"
                + _daoXinScores.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " 个角色，-1=显示原本分数）");
        }

        public void Tick()
        {
            if (_disposed) return;
            if (_uiFakeDepth > 0 && Time.frameCount > _uiFakeFrame)
            {
                _uiFakeDepth = 0;
                RestoreUiFake();
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "界面显示窗口跨帧，已强制恢复原始数据");
            }
            float now = Time.realtimeSinceStartup;
            if (now < _nextApply) return;
            _nextApply = now + ApplyIntervalSeconds;
            if (_leaderboard != null) RefreshLeaderboard();
            ApplyNow();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _uiFakeDepth = 0;
            RestoreUiFake();
            ClearLeaderboard();
        }

        void ApplyNow()
        {
            if (_disposed || _applying) return;
            _applying = true;
            try
            {
                string daoSignature = BuildDaoXinSignature();
                int rank = GetRankTarget();
                bool targetChanged = rank != _lastLoggedRank
                    || !string.Equals(daoSignature, _lastDaoSignature, StringComparison.Ordinal);
                bool refresh = _refreshWidgets;
                _refreshWidgets = false;
                _lastLoggedRank = rank;
                _lastDaoSignature = daoSignature;
                if (targetChanged)
                {
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "本地显示已更新：天梯分 "
                        + TargetText(rank) + "，道心分按角色配置");
                }
                if (targetChanged || refresh)
                {
                    // If the lobby's user panel is closed right now, keep retrying
                    // on the next tick; opening it later also triggers our hooks.
                    if (!RefreshActiveUserInfoItems(rank)) _refreshWidgets = true;
                }
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "应用本地显示失败：" + e.Message);
            }
            finally
            {
                _applying = false;
            }
        }

        bool BeginUiFakeWindow(HookContext h)
        {
            if (_disposed) return true;
            if (_uiFakeDepth == 0)
            {
                _uiFakeApplied = false;
                _uiFakeFrame = Time.frameCount;
                try
                {
                    if (HasAnyFakeTarget())
                    {
                        _overlay.Tick(GetRankTarget(), _daoXinScores, BuildDaoXinSignature());
                        _uiFakeApplied = true;
                    }
                }
                catch (Exception e)
                {
                    _ctx.Log.Warn(RankDreamMessages.LogPrefix + "临时应用界面分数失败：" + e.Message);
                    try { _overlay.Dispose(); } catch (Exception) { }
                    _uiFakeApplied = false;
                }
            }
            _uiFakeDepth++;
            return true;
        }

        void EndUiFakeWindow(HookContext h)
        {
            if (_uiFakeDepth <= 0) return;
            _uiFakeDepth--;
            if (_uiFakeDepth == 0) RestoreUiFake();
        }

        void RestoreUiFake()
        {
            if (!_uiFakeApplied) return;
            try
            {
                _overlay.Dispose();
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "恢复界面分数失败：" + e.Message);
            }
            finally
            {
                _uiFakeApplied = false;
            }
        }

        bool HasAnyFakeTarget()
        {
            if (GetRankTarget() >= 0) return true;
            foreach (KeyValuePair<int, ConfigEntry<int>> pair in _daoXinScores)
                if (NormalizeTarget(pair.Value.Value) >= 0) return true;
            return false;
        }

        static int NormalizeTarget(int value)
        {
            return value < 0 ? ScoreRules.ShowOriginal : ScoreRules.ClampScore(value);
        }

        static string TargetText(int target)
        {
            return target < 0
                ? "原本分数"
                : target.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        int GetRankTarget()
        {
            return NormalizeTarget(_rankScore.Value);
        }

        int GetDaoXinTarget(int charId)
        {
            ConfigEntry<int> entry;
            if (_daoXinScores.TryGetValue(charId, out entry))
                return NormalizeTarget(entry.Value);
            return ScoreRules.ShowOriginal;
        }

        string BuildDaoXinSignature()
        {
            StringBuilder builder = new StringBuilder();
            foreach (KeyValuePair<int, ConfigEntry<int>> pair in _daoXinScores)
            {
                builder.Append(pair.Key.ToString(CultureInfo.InvariantCulture));
                builder.Append('=');
                builder.Append(NormalizeTarget(pair.Value.Value).ToString(CultureInfo.InvariantCulture));
                builder.Append(';');
            }
            return builder.ToString();
        }

        void OnGameDataInit(HookContext h)
        {
            TrySyncConfigFromFinishedBattle("InitData");
            _refreshWidgets = true;
            ApplyNow();
        }

        bool OnProcessLatestBattleInfoPrefix(HookContext h)
        {
            TrySyncConfigFromFinishedBattle("ProcessLatestBattleInfo");
            return true;
        }

        bool OnSettleDaoXinRefreshPrefix(HookContext h)
        {
            if (_disposed) return true;
            try
            {
                if (h.Args == null || h.Args.Length < 1) return true;
                SettleResult result = h.Args[0] as SettleResult;
                _settleDaoCharId = result != null ? result.charId : 0;
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "读取结算道心角色失败：" + e.Message);
            }
            return true;
        }

        bool OnSettleDaoXinAnimPrefix(HookContext h)
        {
            if (_disposed || h.Args == null || h.Args.Length < 3) return true;
            try
            {
                int target = GetDaoXinTarget(_settleDaoCharId);
                if (target < 0) return true;
                int begin = (int)h.Args[0];
                int end = (int)h.Args[1];
                int diff = end - begin;
                h.Args[0] = target;
                h.Args[1] = target + diff;
                _ctx.Log.Info(RankDreamMessages.LogPrefix + "结算界面道心分使用配置值：角色"
                    + _settleDaoCharId.ToString(CultureInfo.InvariantCulture) + "，"
                    + target.ToString(CultureInfo.InvariantCulture) + " + ("
                    + diff.ToString(CultureInfo.InvariantCulture) + ") -> "
                    + (target + diff).ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写结算道心分动画失败：" + e.Message);
            }
            return true;
        }

        bool OnSettleRankRefreshPrefix(HookContext h)
        {
            _settleRankAnimPatched = false;
            return true;
        }

        bool OnSettleRankAnimPrefix(HookContext h)
        {
            if (_disposed || h.Args == null || h.Args.Length < 3) return true;
            if (_settleRankAnimPatched) return true;
            _settleRankAnimPatched = true;
            try
            {
                int target = GetRankTarget();
                if (target < 0) return true;
                int begin = (int)h.Args[0];
                int end = (int)h.Args[1];
                int diff = end - begin;
                h.Args[0] = target;
                h.Args[1] = target + diff;
                _ctx.Log.Info(RankDreamMessages.LogPrefix + "结算界面天梯分使用配置值："
                    + target.ToString(CultureInfo.InvariantCulture) + " + ("
                    + diff.ToString(CultureInfo.InvariantCulture) + ") -> "
                    + (target + diff).ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写结算天梯分动画失败：" + e.Message);
            }
            return true;
        }

        /// <summary>
        /// When the server hands over the newest completed battle, roll the
        /// configured display target by the original delta of that battle and
        /// persist it through the config entry. -1 means "show the real score"
        /// and is never changed automatically.
        /// </summary>
        void TrySyncConfigFromFinishedBattle(string source)
        {
            if (_disposed) return;
            try
            {
                DataStat stat = GameDataManager.dataStat;
                RecentBattleInfo info = stat != null ? stat.latestBattleInfo : null;
                if (info == null || string.IsNullOrEmpty(info.gameId)) return;
                string key = RecordKey(info);
                if (key == _lastSyncedBattleKey) return;
                _lastSyncedBattleKey = key;

                int rankTarget = GetRankTarget();
                int daoTarget = GetDaoXinTarget(info.charId);
                _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 来源=" + source
                    + "，新战绩=" + key + "，mode=" + info.gameMode.ToString(CultureInfo.InvariantCulture)
                    + "，charId=" + info.charId.ToString(CultureInfo.InvariantCulture)
                    + "，天梯增减=" + info.diffRankScore.ToString(CultureInfo.InvariantCulture)
                    + "，道心=" + info.isDaoXinRank.ToString()
                    + "，道心增减=" + info.diffDaoXinRankScore.ToString(CultureInfo.InvariantCulture)
                    + "，当前天梯配置=" + TargetText(rankTarget)
                    + "，当前该角色道心配置=" + TargetText(daoTarget));

                if (info.gameMode != (int)GameMode.RankMode)
                {
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 非 RankMode，跳过配置回写");
                    return;
                }

                if (rankTarget < 0)
                {
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 天梯配置为 -1，保持原本分数，不回写");
                }
                else
                {
                    int next = ScoreRules.ClampScore(rankTarget + info.diffRankScore);
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 天梯配置 "
                        + rankTarget.ToString(CultureInfo.InvariantCulture) + " + ("
                        + info.diffRankScore.ToString(CultureInfo.InvariantCulture) + ") -> "
                        + next.ToString(CultureInfo.InvariantCulture));
                    if (next != rankTarget) _rankScore.Value = next;
                }

                if (!info.isDaoXinRank)
                {
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 本局不是道心模式，不改角色道心配置");
                    return;
                }
                if (daoTarget < 0)
                {
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 该角色道心配置为 -1，保持原本分数，不回写");
                    return;
                }
                ConfigEntry<int> daoEntry;
                if (!_daoXinScores.TryGetValue(info.charId, out daoEntry))
                {
                    _ctx.Log.Warn(RankDreamMessages.LogPrefix + "[结算同步] 找不到该角色的道心配置，charId=" + info.charId.ToString(CultureInfo.InvariantCulture));
                    return;
                }
                int nextDao = ScoreRules.ClampScore(daoTarget + info.diffDaoXinRankScore);
                _ctx.Log.Info(RankDreamMessages.LogPrefix + "[结算同步] 角色"
                    + info.charId.ToString(CultureInfo.InvariantCulture) + "道心配置 "
                    + daoTarget.ToString(CultureInfo.InvariantCulture) + " + ("
                    + info.diffDaoXinRankScore.ToString(CultureInfo.InvariantCulture) + ") -> "
                    + nextDao.ToString(CultureInfo.InvariantCulture));
                if (nextDao != daoTarget) daoEntry.Value = nextDao;
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "[结算同步] 处理失败：" + e.Message);
            }
        }

        void OnUserInfoItemEnabled(HookContext h)
        {
            if (_disposed) return;
            // OnEnable can run before UserInfoItem.OnStart on first activation.
            // Let the lifecycle callbacks finish, then refresh the living badge.
            _ctx.MainThread.Delay(0.10f, delegate
            {
                if (_disposed) return;
                _refreshWidgets = true;
                ApplyNow();
            });
        }

        bool RefreshActiveUserInfoItems(int rank)
        {
            try
            {
                // UserInfoItem is a hot-update object, not a UnityEngine.Object.
                // Enumerate the Unity-side ILR bridges so this also works when the
                // visible card is mounted outside UserPanel (the lobby header case).
                UnityEngine.Object[] bridges = UnityEngine.Object.FindObjectsOfType(typeof(ILRComponentBridge));
                if (bridges == null) return false;
                bool any = false;
                for (int i = 0; i < bridges.Length; i++)
                {
                    ILRComponentBridge bridge = bridges[i] as ILRComponentBridge;
                    if (bridge == null || !bridge.isILRInitialized) continue;
                    string script = bridge.scriptName;
                    if (string.IsNullOrEmpty(script)) continue;
                    if (script.IndexOf("UserInfoItem", StringComparison.Ordinal) >= 0)
                    {
                        UserInfoItem item = bridge.GetILRObject<UserInfoItem>();
                        if (item == null) continue;
                        RefreshUserInfoItem(item, rank);
                        any = true;
                    }
                    else if (script == "PlayerInfoItem")
                    {
                        PlayerInfoItem item = bridge.GetILRObject<PlayerInfoItem>();
                        if (item == null) continue;
                        try
                        {
                            // Empty seats have no playerInfo and RefreshProfile is
                            // not safe for them; skip those. Our postfix changes
                            // only the seat whose CustomProfile.uid is ourselves.
                            item.RefreshProfile();
                            any = true;
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                if (any && !_loggedWidgetRefresh)
                {
                    _loggedWidgetRefresh = true;
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "已重绘常驻资料卡/房间玩家卡的天梯段位徽章");
                }
                return any;
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "刷新大厅资料卡失败：" + e.Message);
                return false;
            }
        }

        void RefreshUserInfoItem(UserInfoItem item, int rank)
        {
            RankSegmentSimpleItem badge = item.rankSegmentSimpleItem;
            if (badge != null)
            {
                if (rank >= 0) badge.SetData(rank);
                else
                {
                    // Switching back to -1 must also repaint widgets that had a
                    // fake score cached on them; read the now-restored real score.
                    try
                    {
                        DataStat stat = GameDataManager.dataStat;
                        if (stat != null) badge.SetData(ScoreRules.ClampScore(stat.rankScore));
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            item.RefreshCharacter();
        }

        int LeaderboardTarget(int charId)
        {
            return charId == 0 ? GetRankTarget() : GetDaoXinTarget(charId);
        }

        void OnLeaderboardSelfRefreshPostfix(HookContext h)
        {
            if (_disposed || h.Args.Length < 2) return;
            ClearLeaderboard(false);
            try
            {
                int charId = (int)h.Args[1];
                if (charId < 0) return;
                // Default -1 means "show the real board": don't even create an
                // overlay, so the disabled state never touches leaderboard fields.
                if (LeaderboardTarget(charId) < 0) return;
                _leaderboard = new LeaderboardOverlay((DaoXinLeaderboardSelfItem)h.Instance,
                    (int)h.Args[0], charId, _ctx.Log);
                _leaderboard.SetScore(LeaderboardTarget(charId));
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "[榜单] 读取排行榜失败：" + e.GetType().Name + " " + e.Message);
            }
        }

        bool OnRankSelection(HookContext h)
        {
            return OnLeaderboardSelection(h, 0);
        }

        bool OnDaoXinSelection(HookContext h)
        {
            return OnLeaderboardSelection(h, ((LeaderboardPanel)h.Instance).characterId);
        }

        bool OnLeaderboardSelection(HookContext h, int charId)
        {
            if (_disposed || _leaderboard == null || _leaderboard.CharId != charId) return true;
            try
            {
                _leaderboard.Select((LeaderboardPanel)h.Instance, h, LeaderboardTarget(charId));
            }
            catch (Exception e)
            {
                ClearLeaderboard();
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "[榜单] 重排失败：" + e.GetType().Name + " " + e.Message);
            }
            return true;
        }

        void RefreshLeaderboard()
        {
            try
            {
                _leaderboard.Refresh(LeaderboardTarget(_leaderboard.CharId));
            }
            catch (Exception e)
            {
                ClearLeaderboard();
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "[榜单] 更新本地排名失败：" + e.GetType().Name + " " + e.Message);
            }
        }

        bool OnLeaderboardHide(HookContext h)
        {
            ClearLeaderboard();
            return true;
        }

        void ClearLeaderboard(bool restoreLabels = true)
        {
            LeaderboardOverlay previous = _leaderboard;
            _leaderboard = null;
            if (previous == null) return;
            try { previous.Restore(restoreLabels); }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "还原排行榜失败：" + e.Message);
            }
        }

        void OnRoomDaoXinRefreshPostfix(HookContext h)
        {
            if (_disposed) return;
            try
            {
                RoomDaoXinPart item = h.Instance as RoomDaoXinPart;
                if (item == null || h.Args == null || h.Args.Length < 1) return;
                int charId = (int)h.Args[0];
                int target = GetDaoXinTarget(charId);
                if (target < 0) return;
                TextMeshProUGUI label = item.FindComponent<TextMeshProUGUI>("DaoXinScoreLabel", true);
                if (label != null) label.text = target.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写房间道心分失败：" + e.Message);
            }
        }

        void OnRecordRankPostfix(HookContext h)
        {
            if (_disposed) return;
            try
            {
                GameRecordRankItem item = h.Instance as GameRecordRankItem;
                if (item == null || h.Args == null || h.Args.Length < 1) return;
                RecentBattleInfo info = h.Args[0] as RecentBattleInfo;
                if (info == null || info.gameMode != (int)GameMode.RankMode) return;
                // This row belongs to another player's shared record; leave it alone.
                if (!string.IsNullOrEmpty(info.uid) && info.uid != GameClientUtil.uid) return;

                TextMeshProUGUI label = item.FindComponent<TextMeshProUGUI>("RankScoreLabel", true);
                if (label == null) return;
                string daoLabel = StringExtensions.Translate("道心", null, null);
                string ladderLabel = StringExtensions.Translate("天梯", null, null);
                bool showLadderLine = info.isDaoXinRank && info.beginDaoXinRankScore >= info.beginRankScore;
                int rankTarget = GetRankTarget();
                int daoTarget = GetDaoXinTarget(info.charId);
                bool needRewrite = info.isDaoXinRank
                    ? (daoTarget >= 0 || (showLadderLine && rankTarget >= 0))
                    : rankTarget >= 0;
                if (!needRewrite) return;
                int rankTotal, daoTotal;
                bool chained = TryGetRollingRecordScores(info, out rankTotal, out daoTotal);
                if (chained && !_loggedRecordChain)
                {
                    _loggedRecordChain = true;
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "战绩总分已改为从配置值按原始增减分向前倒推");
                }
                int originalRank = info.beginRankScore + info.diffRankScore;
                int originalDao = info.beginDaoXinRankScore + info.diffDaoXinRankScore;
                int displayRank = rankTarget >= 0
                    ? (chained ? rankTotal : rankTarget) : originalRank;
                int displayDao = daoTarget >= 0
                    ? (chained ? daoTotal : daoTarget) : originalDao;
                label.text = ScoreRules.BuildRecordRankText(
                    info.isDaoXinRank, showLadderLine, daoLabel, ladderLabel,
                    displayRank, displayDao,
                    info.diffRankScore, info.diffDaoXinRankScore);
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写战绩行失败：" + e.Message);
            }
        }

        /// <summary>
        /// Newest RankMode record ends at the configured ladder score; each older
        /// record's total is the next newer total minus that newer record's original
        /// delta. The DaoXin line follows the same walk-back using only DaoXin
        /// deltas. Scores themselves are never written back to the record objects.
        /// </summary>
        bool TryGetRollingRecordScores(RecentBattleInfo target, out int rankTotal, out int daoTotal)
        {
            rankTotal = 0;
            daoTotal = 0;
            if (target == null) return false;
            List<RecentBattleInfo> all = new List<RecentBattleInfo>();
            HashSet<string> seen = new HashSet<string>();
            AddDistinctRecords(all, seen, LocalDataManager.recentBattleDatas);
            DataStat dataStat = GameDataManager.dataStat;
            if (dataStat != null) AddDistinctRecords(all, seen, dataStat.recentBattleInfos);
            // Manual insertion sort: passing a hot-update comparison delegate
            // into List<T>.Sort is rejected by the mod checker (YX008).
            for (int i = 1; i < all.Count; i++)
            {
                RecentBattleInfo current = all[i];
                int j = i - 1;
                while (j >= 0 && RecordIsNewer(current, all[j]))
                {
                    all[j + 1] = all[j];
                    j--;
                }
                all[j + 1] = current;
            }

            int rankRemaining = GetRankTarget();
            int daoRemaining = GetDaoXinTarget(target.charId);
            bool trackRank = rankRemaining >= 0;
            bool trackDao = daoRemaining >= 0;
            for (int i = 0; i < all.Count; i++)
            {
                RecentBattleInfo record = all[i];
                if (record.gameMode != (int)GameMode.RankMode) continue;
                if (!string.IsNullOrEmpty(record.uid) && record.uid != GameClientUtil.uid) continue;
                if (SameRecord(record, target))
                {
                    rankTotal = rankRemaining;
                    daoTotal = daoRemaining;
                    return true;
                }
                // This record is newer than the one we are looking for, so its
                // delta has to be undone before reaching the older total.
                if (trackRank) rankRemaining -= record.diffRankScore;
                if (trackDao && record.isDaoXinRank && record.charId == target.charId)
                    daoRemaining -= record.diffDaoXinRankScore;
            }
            return false;
        }

        static void AddDistinctRecords(List<RecentBattleInfo> destination, HashSet<string> seen,
            List<RecentBattleInfo> source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                RecentBattleInfo info = source[i];
                if (info == null) continue;
                string key = RecordKey(info);
                if (seen.Add(key)) destination.Add(info);
            }
        }

        static bool SameRecord(RecentBattleInfo a, RecentBattleInfo b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            return RecordKey(a) == RecordKey(b);
        }

        static bool RecordIsNewer(RecentBattleInfo left, RecentBattleInfo right)
        {
            if (left.beginTs != right.beginTs) return left.beginTs > right.beginTs;
            return left.endTs > right.endTs;
        }

        static string RecordKey(RecentBattleInfo info)
        {
            return (info.gameId ?? string.Empty) + "|"
                + info.battleRank.ToString(CultureInfo.InvariantCulture) + "|"
                + info.beginTs.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The "天梯" room / character selection screen shows a player seat via
        /// PlayerInfoItem. That widget reads CustomProfile.rankScore from the room
        /// player's packed public profile, not GameDataManager.dataStat. Replace
        /// only the local copy for our own seat; other seats keep their real data.
        /// </summary>
        void OnPlayerInfoProfilePostfix(HookContext h)
        {
            if (_disposed) return;
            try
            {
                PlayerInfoItem item = h.Instance as PlayerInfoItem;
                if (item == null) return;
                CustomProfile profile = item.customProfile;
                if (profile == null) return;
                if (!GameClientUtil.IsSelf(profile.uid)) return;

                int rank = GetRankTarget();
                int dao = GetDaoXinTarget(profile.characterId);
                bool changed = false;
                if (rank >= 0)
                {
                    profile.rankScore = rank;
                    profile.bestRankScore = rank;
                    item.rankSegmentSmallItem.SetData(rank, profile.equipedDaoYins, profile.uid);
                    item.rankSegmentSmallItem.SetRankNumberDisplay(true);
                    item.rankSegmentSmallItem.SetDaoYinAligment((TextAnchor)4);
                    item.taSegmentItem.SetData(rank);
                    changed = true;
                }
                if (dao >= 0)
                {
                    profile.daoXinRankScore = dao;
                    changed = true;
                }
                if (changed && !_loggedPlayerInfoRefresh)
                {
                    _loggedPlayerInfoRefresh = true;
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "已重绘天梯房间/选角玩家卡的天梯徽章");
                }
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写房间玩家卡失败：" + e.Message);
            }
        }

        /// <summary>
        /// The short loading screen after matchmaking ("61%") uses
        /// MatchingEndCharacterItem. Its MatchPlayerInfo.rankScore also drives the
        /// rank frame and, in DaoXin rank, the "道心分" line. Set the local self
        /// object before the async SetData reads it after its awaits.
        /// </summary>
        bool OnMatchingEndCharacterDataPrefix(HookContext h)
        {
            if (_disposed) return true;
            try
            {
                if (h.Args == null || h.Args.Length < 1) return true;
                MatchPlayerInfo data = h.Args[0] as MatchPlayerInfo;
                if (data == null || !GameClientUtil.IsSelf(data.uid)) return true;
                if (data.gameMode == GameMode.VersusMode)
                    return true; // this branch displays 对弈分, not 天梯分
                int target = data.gameMode == GameMode.RankMode && data.isDaoXinRank
                    ? GetDaoXinTarget(data.charId) : GetRankTarget();
                if (target < 0) return true;
                data.rankScore = target;
                if (!_loggedMatchingEndRefresh)
                {
                    _loggedMatchingEndRefresh = true;
                    _ctx.Log.Info(RankDreamMessages.LogPrefix + "已重绘对局加载界面的玩家徽章/道心分");
                }
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写对局加载界面失败：" + e.Message);
            }
            return true;
        }

        /// <summary>
        /// Change the self MatchPlayerInfo at the data entry point of the
        /// match-found / loading panel as well. This runs before its async
        /// MatchingEndCharacterItem.SetData calls and also covers NormalMode
        /// (ordinary ladder) in addition to RankMode.
        /// </summary>
        bool OnMatchingSuccessShowPrefix(HookContext h)
        {
            if (_disposed) return true;
            try
            {
                if (h.Args == null || h.Args.Length < 1) return true;
                System.Collections.Generic.List<MatchPlayerInfo> datas =
                    h.Args[0] as System.Collections.Generic.List<MatchPlayerInfo>;
                if (datas == null) return true;
                int rank = GetRankTarget();
                for (int i = 0; i < datas.Count; i++)
                {
                    MatchPlayerInfo data = datas[i];
                    if (data == null || !GameClientUtil.IsSelf(data.uid)) continue;
                    if (!_loggedMatchingModeProbe)
                    {
                        _loggedMatchingModeProbe = true;
                        _ctx.Log.Info(RankDreamMessages.LogPrefix + "匹配成功数据：自己 mode="
                            + ((int)data.gameMode).ToString(System.Globalization.CultureInfo.InvariantCulture)
                            + "，道心模式=" + data.isDaoXinRank.ToString() + "，rankScore="
                            + data.rankScore.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    }
                    if (data.gameMode == GameMode.VersusMode)
                        continue; // this branch displays 对弈分, not 天梯分
                    int dao = GetDaoXinTarget(data.charId);
                    int target = data.gameMode == GameMode.RankMode && data.isDaoXinRank ? dao : rank;
                    if (target < 0) continue;
                    data.rankScore = target;
                    if (!_loggedMatchingEndRefresh)
                    {
                        _loggedMatchingEndRefresh = true;
                        _ctx.Log.Info(RankDreamMessages.LogPrefix + "已重绘对局加载界面的玩家徽章/道心分");
                    }
                }
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "改写匹配成功加载数据失败：" + e.Message);
            }
            return true;
        }

        void TryHookPostfix(string type, string method, int paramCount, Action<HookContext> handler, string label)
        {
            try
            {
                ISubscription sub = _ctx.Hooks.Postfix(type, method, paramCount, handler);
                if (sub == null)
                    _ctx.Log.Warn(RankDreamMessages.LogPrefix + "钩子没挂上：" + label);
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "钩子异常：" + label + "：" + e.Message);
            }
        }

        void TryHookPrefix(string type, string method, int paramCount, Func<HookContext, bool> handler, string label)
        {
            try
            {
                ISubscription sub = _ctx.Hooks.Prefix(type, method, paramCount, handler);
                if (sub == null)
                    _ctx.Log.Warn(RankDreamMessages.LogPrefix + "钩子没挂上：" + label);
            }
            catch (Exception e)
            {
                _ctx.Log.Warn(RankDreamMessages.LogPrefix + "钩子异常：" + label + "：" + e.Message);
            }
        }
    }
}
#endif
