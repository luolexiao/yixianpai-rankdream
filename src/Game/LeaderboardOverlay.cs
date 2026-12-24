#if YX_GAME
using System;
using System.Collections.Generic;
using System.Globalization;
using Proto;
using TMPro;
using Yx.ModSdk;
using Yx.Shared;

namespace YxRankDream.Game
{
    internal sealed class LeaderboardOverlay
    {
        public readonly int CharId;
        readonly int _season;
        readonly TextMeshProUGUI _score;
        readonly TextMeshProUGUI _rank;
        readonly string _originalScore;
        LeaderboardPanel _panel;
        ILRFancyScrollRectView _view;
        List<DaoXinLeaderboardCellData> _cells;
        List<LeaderboardInfo> _source;
        LeaderboardInfo[] _display;
        int _target = -1;
        string _rankText;
        readonly ModLog _log;
        bool _reported;

        public LeaderboardOverlay(DaoXinLeaderboardSelfItem item, int season, int charId, ModLog log)
        {
            CharId = charId;
            _season = season;
            _log = log;
            _score = item.FindComponent<TextMeshProUGUI>("ScoreLabel", true);
            _originalScore = _score.text;
            _rank = item.FindILRComponent<SelfDaoXinRankItem>("SelfDaoXinRankItem")
                .FindComponent<TextMeshProUGUI>("RankLabel", true);
        }

        string LogPrefix()
        {
            return RankDreamMessages.LogPrefix + "[榜单] 赛季=" + _season.ToString(CultureInfo.InvariantCulture)
                + " 角色=" + CharId.ToString(CultureInfo.InvariantCulture) + " ";
        }

        bool Skip(string reason)
        {
            if (!_reported) _log.Warn(LogPrefix() + reason);
            _reported = true;
            return false;
        }

        public void SetScore(int target)
        {
            string score = target < 0 ? _originalScore : target.ToString(CultureInfo.InvariantCulture);
            if (_score != null && _score.text != score) _score.text = score;
            if (target >= 0 && _target != target)
            {
                _reported = false;
                _log.Info(LogPrefix() + "目标分=" + score);
            }
            _target = target;
        }

        static bool SameRow(LeaderboardInfo row, object selected)
        {
            if (row == null || selected == null) return false;
            if (ReferenceEquals(row, selected)) return true;
            string uid = (string)Refl.Get(row, "uid");
            return !string.IsNullOrEmpty(uid) && uid == (string)Refl.Get(selected, "uid")
                && (int)Refl.Get(row, "rankScore") == (int)Refl.Get(selected, "rankScore");
        }

        // Both parts call this synchronous selection callback after UpdateDatas, and again on click.
        public void Select(LeaderboardPanel panel, HookContext h, int target)
        {
            if (panel.showingSeasonId != _season || h.Args.Length == 0) return;
            if (_panel == null)
            {
                _panel = panel;
                object part = Refl.Get(panel, CharId == 0 ? "m_RankLeaderboardPart" : "m_DaoXinLeaderboardPart");
                _view = (ILRFancyScrollRectView)Refl.Get(part, "m_View");
                _cells = (List<DaoXinLeaderboardCellData>)Refl.Get(part, "m_Datas");
            }
            int selected = _view.SelectedIndex;
            if (_display != null && selected >= 0 && selected < _display.Length
                && ReferenceEquals(h.Args[0], _display[selected])) return;

            Leaderboard board = LeaderboardPanel.GetLeaderboard(_season, CharId);
            List<LeaderboardInfo> infos = (List<LeaderboardInfo>)Refl.Get(board, "infos");
            if (infos == null || infos.Count == 0)
            {
                _source = null;
                _display = null;
                _rankText = null;
                if (target >= 0) Skip("尚未取得榜单行");
                return;
            }
            if (selected < 0 || selected >= infos.Count || !SameRow(infos[selected], h.Args[0]))
            {
                // An older async refresh may have rebound the same cells after a season/character switch.
                if (_display != null && ReferenceEquals(_source, infos))
                {
                    Bind(_display);
                    h.Args[0] = SelectedInfo();
                }
                else if (target >= 0) Skip("当前选中行与榜单不匹配，等待刷新");
                return;
            }
            _source = infos;
            _display = null;
            _rankText = null;
            SetScore(target);
            if (target >= 0 && Project(target)) h.Args[0] = SelectedInfo();
        }

        public void Refresh(int target)
        {
            if (_score == null || !_score.gameObject.activeInHierarchy) return;
            if (target != _target)
            {
                SetScore(target);
                if (_source != null)
                {
                    if (target >= 0 && Project(target)) ShowSelection();
                    else Restore(true);
                }
            }
            if (_rankText != null && _rank != null && _rank.text != _rankText) _rank.text = _rankText;
        }

        bool Project(int target)
        {
            string uid = GameClientUtil.uid;
            if (string.IsNullOrEmpty(uid)) return Skip("未取得本地玩家 ID");
            int[] scores = new int[_source.Count];
            int self = -1;
            for (int i = 0; i < scores.Length; i++)
            {
                LeaderboardInfo info = _source[i];
                if (info == null) return Skip("榜单存在空行");
                scores[i] = (int)Refl.Get(info, "rankScore");
                if ((string)Refl.Get(info, "uid") == uid)
                {
                    if (self != -1) return Skip("本地玩家在榜中重复");
                    self = i;
                }
            }
            LeaderboardOrder order = LeaderboardOrder.Build(scores, self, target, CharId);
            if (order == null) return Skip("榜单为空或分数顺序异常");
            LeaderboardInfo[] rows = new LeaderboardInfo[order.Sources.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                int index = order.Sources[i];
                bool mine = index == LeaderboardOrder.Self;
                if (mine) index = self;
                LeaderboardInfo row = index < 0 ? CreateSelf(uid) : CopyPlayer(_source[index]);
                Refl.Set(row, "rank", order.Ranks[i]);
                Refl.Set(row, "rankScore", mine ? target : scores[index]);
                rows[i] = row;
            }
            _display = rows;
            Bind(rows);
            _rankText = order.SelfRank == 0
                ? rows.Length.ToString(CultureInfo.InvariantCulture) + "+"
                : ProjectUtils.GetRankString(order.SelfRank);
            if (_rank != null) _rank.text = _rankText;
            _log.Info(LogPrefix() + "已重排 行数=" + rows.Length.ToString(CultureInfo.InvariantCulture)
                + " 目标分=" + target.ToString(CultureInfo.InvariantCulture) + " 名次=" + _rankText);
            _reported = true;
            return true;
        }

        LeaderboardInfo CreateSelf(string uid)
        {
            LeaderboardInfo row = new LeaderboardInfo();
            Refl.Set(row, "uid", uid);
            Refl.Set(row, "username", GameDataManager.username.Value);
            if (CharId == 0)
                CopyKanban(row, Refl.Get(GameDataManager.gameData, "kanbanData"));
            else
            {
                object skin = SettingsManager.GetLastCharacterSkinInfo(CharId);
                Refl.Set(row, "skin", Refl.Get(skin, "skin"));
                Refl.Set(row, "skinColor", Refl.Get(skin, "color"));
            }
            return row;
        }

        LeaderboardInfo CopyPlayer(LeaderboardInfo player)
        {
            LeaderboardInfo row = new LeaderboardInfo();
            Refl.Set(row, "uid", Refl.Get(player, "uid"));
            Refl.Set(row, "username", Refl.Get(player, "username"));
            if (CharId == 0) CopyKanban(row, Refl.Get(player, "kanbanData"));
            else
            {
                Refl.Set(row, "skin", Refl.Get(player, "skin"));
                Refl.Set(row, "skinColor", Refl.Get(player, "skinColor"));
            }
            return row;
        }

        static void CopyKanban(LeaderboardInfo row, object source)
        {
            if (source == null) return;
            object target = Refl.Get(row, "kanbanData");
            Refl.Set(target, "usingCharacter", Refl.Get(source, "usingCharacter"));
            Refl.Set(target, "usingSkin", Refl.Get(source, "usingSkin"));
            Refl.Set(target, "usingScene", Refl.Get(source, "usingScene"));
        }

        void Bind(LeaderboardInfo[] rows)
        {
            // The scroll view and the part's click handler share these cell wrappers.
            DaoXinLeaderboardCellData[] cells = new DaoXinLeaderboardCellData[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                cells[i] = _cells[i];
                Refl.Set(cells[i], "info", rows[i]);
            }
            if (rows.Length == _view.DataCount) Refl.CallView(_view, "RefreshView");
            else Refl.CallView(_view, "UpdateDatas", (object)cells);
            if (rows.Length > 0 && (_view.SelectedIndex < 0 || _view.SelectedIndex >= rows.Length))
                Refl.CallView(_view, "UpdateSelection", 0, true);
        }

        LeaderboardInfo SelectedInfo()
        {
            int index = _view.SelectedIndex;
            if (index < 0) return null;
            if (_display != null) return index < _display.Length ? _display[index] : null;
            return index < _source.Count ? _source[index] : null;
        }

        void ShowSelection()
        {
            if (CharId == 0) _panel.OnRankShowingInfoChanged(SelectedInfo());
            else _panel.OnDaoXinShowingInfoChanged(SelectedInfo());
        }

        public void Restore(bool restoreLabels)
        {
            _rankText = null;
            if (restoreLabels && (_target >= 0 || _display != null))
            {
                SetScore(-1);
                if (_rank != null)
                {
                    RankData data = LeaderboardPanel.GetRankData(_season, CharId);
                    _rank.text = ProjectUtils.GetRankString((int)Refl.Get(data, "rank"));
                }
            }
            if (_display == null || ReferenceEquals(_view, null)) return;
            _display = null;
            Bind(_source.ToArray());
            if (restoreLabels && _score != null && _score.gameObject.activeInHierarchy) ShowSelection();
        }
    }
}
#endif
