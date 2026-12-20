#if YX_GAME
using System;
using System.Collections.Generic;
using Proto;
using Yx.ModSdk;

namespace YxRankDream.Game
{
    /// <summary>
    /// Mutates only the numeric display fields of the in-memory local DataStat and
    /// keeps the original values for restoration. No protocol message is created
    /// or sent here.
    /// </summary>
    internal sealed class FakeRankOverlay
    {
        sealed class RankEntryBackup
        {
            public int CharId;
            public bool Existed;
            public int Original;
        }

        sealed class ModeRankBackup
        {
            public ModeStat Mode;
            public int OriginalRank;
            public int OriginalBest;
        }

        sealed class CharBackup
        {
            public int CharId;
            public bool Existed;
            public CharacterStat OriginalObject;
            public int OriginalRank;
            public int OriginalBest;
        }

        sealed class ModeDaoBackup
        {
            public ModeStat Mode;
            public List<CharBackup> Chars = new List<CharBackup>();
        }

        readonly ModContext _ctx;
        readonly List<int> _charIds = new List<int>();
        readonly List<RankEntryBackup> _rankEntries = new List<RankEntryBackup>();
        readonly List<ModeRankBackup> _rankModes = new List<ModeRankBackup>();
        readonly List<ModeDaoBackup> _daoModes = new List<ModeDaoBackup>();
        readonly Dictionary<int, int> _targetDaoByChar = new Dictionary<int, int>();

        DataStat _stat;
        bool _active;
        int _targetRank;
        string _targetDaoSignature = string.Empty;
        int _originalRankScore;
        int _originalBestRankScore;

        public FakeRankOverlay(ModContext ctx)
        {
            _ctx = ctx;
        }

        public void Tick(int rankScore, Dictionary<int, ConfigEntry<int>> daoScores, string daoSignature)
        {
            int rank = rankScore < 0 ? ScoreRules.ShowOriginal : ScoreRules.ClampScore(rankScore);
            DataStat stat = CurrentStat();
            if (stat == null)
            {
                if (_active) ClearState();
                return;
            }

            if (!_active)
            {
                _stat = stat;
                _targetRank = rank;
                _targetDaoSignature = daoSignature ?? string.Empty;
                CaptureAndApply(daoScores);
                return;
            }

            if (!ReferenceEquals(_stat, stat))
            {
                // The game replaced its local stats object; the old object is no
                // longer displayed anywhere we own.
                Restore();
                ClearState();
                _stat = stat;
                _targetRank = rank;
                _targetDaoSignature = daoSignature ?? string.Empty;
                CaptureAndApply(daoScores);
                return;
            }

            if (_targetRank != rank
                || !string.Equals(_targetDaoSignature, daoSignature ?? string.Empty, StringComparison.Ordinal))
            {
                Restore();
                ClearState();
                _stat = stat;
                _targetRank = rank;
                _targetDaoSignature = daoSignature ?? string.Empty;
                CaptureAndApply(daoScores);
                return;
            }

            Reapply();
        }

        public void Dispose()
        {
            if (_active)
            {
                DataStat current = CurrentStat();
                if (ReferenceEquals(current, _stat)) Restore();
            }
            ClearState();
        }

        static DataStat CurrentStat()
        {
            try
            {
                TotalGameData total = GameDataManager.totalGameData;
                return total != null ? total.dataStat : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        void ClearState()
        {
            _active = false;
            _stat = null;
            _charIds.Clear();
            _rankEntries.Clear();
            _rankModes.Clear();
            _daoModes.Clear();
            _targetDaoByChar.Clear();
            _targetDaoSignature = string.Empty;
        }

        int ResolveDaoTarget(int charId, Dictionary<int, ConfigEntry<int>> daoScores)
        {
            ConfigEntry<int> entry;
            if (daoScores != null && daoScores.TryGetValue(charId, out entry))
                return entry.Value < 0 ? ScoreRules.ShowOriginal : ScoreRules.ClampScore(entry.Value);
            return ScoreRules.ShowOriginal;
        }

        int TargetDao(int charId)
        {
            int target;
            return _targetDaoByChar.TryGetValue(charId, out target) ? target : ScoreRules.ShowOriginal;
        }

        void CaptureAndApply(Dictionary<int, ConfigEntry<int>> daoScores)
        {
            if (_stat == null) return;

            CollectedCharIds();
            _targetDaoByChar.Clear();
            for (int i = 0; i < _charIds.Count; i++)
            {
                int id = _charIds[i];
                _targetDaoByChar[id] = ResolveDaoTarget(id, daoScores);
            }

            // Create the current-season ModeStat entries while the real top-level
            // rankScore is still intact (these helpers copy it into a new entry).
            int season = -10000;
            try
            {
                season = ConfigManager.GetCurrentSeasonId();
                _stat.GetRankSeasonModeStat(season);
                _stat.GetDaoXinSeasonModeStat(season);
            }
            catch (Exception)
            {
            }

            _originalRankScore = _stat.rankScore;
            _originalBestRankScore = _stat.bestRankScore;

            CaptureRankModes();
            CaptureDaoModes();
            CaptureDaoXinRanks();

            _active = true;
            if (_targetRank >= 0)
            {
                _stat.rankScore = _targetRank;
                _stat.bestRankScore = _targetRank;
            }
        }

        void CaptureRankModes()
        {
            _rankModes.Clear();
            if (_stat.rankTotalStat != null)
            {
                AddRankMode(_stat.rankTotalStat);
            }
            if (_stat.rankSeasonStats != null)
            {
                foreach (KeyValuePair<int, ModeStat> pair in _stat.rankSeasonStats)
                    if (pair.Value != null) AddRankMode(pair.Value);
            }
        }

        void AddRankMode(ModeStat mode)
        {
            ModeRankBackup backup = new ModeRankBackup();
            backup.Mode = mode;
            backup.OriginalRank = mode.rankScore;
            backup.OriginalBest = mode.bestRankScore;
            _rankModes.Add(backup);
            if (_targetRank >= 0)
            {
                mode.rankScore = _targetRank;
                mode.bestRankScore = _targetRank;
            }
        }

        void CaptureDaoModes()
        {
            _daoModes.Clear();
            if (_stat.daoXinTotalStat != null) AddDaoMode(_stat.daoXinTotalStat);
            if (_stat.daoXinSeasonStats != null)
            {
                foreach (KeyValuePair<int, ModeStat> pair in _stat.daoXinSeasonStats)
                    if (pair.Value != null) AddDaoMode(pair.Value);
            }
        }

        void AddDaoMode(ModeStat mode)
        {
            ModeDaoBackup backup = new ModeDaoBackup();
            backup.Mode = mode;
            for (int i = 0; i < _charIds.Count; i++)
            {
                int id = _charIds[i];
                int target = TargetDao(id);
                if (target < 0) continue;
                if (mode.charStatMap == null) mode.charStatMap = new Dictionary<int, CharacterStat>();
                CharacterStat cs;
                bool existed = mode.charStatMap.TryGetValue(id, out cs);
                CharBackup cb = new CharBackup();
                cb.CharId = id;
                cb.Existed = existed;
                cb.OriginalObject = cs;
                if (cs != null)
                {
                    cb.OriginalRank = cs.daoXinRankScore;
                    cb.OriginalBest = cs.bestDaoXinRankScore;
                }
                backup.Chars.Add(cb);

                if (cs == null)
                {
                    cs = new CharacterStat();
                    cs.id = id;
                    mode.charStatMap[id] = cs;
                }
                cs.daoXinRankScore = target;
                cs.bestDaoXinRankScore = target;
            }
            if (backup.Chars.Count > 0) _daoModes.Add(backup);
        }

        void CaptureDaoXinRanks()
        {
            _rankEntries.Clear();
            for (int i = 0; i < _charIds.Count; i++)
            {
                int id = _charIds[i];
                int target = TargetDao(id);
                if (target < 0) continue;
                if (_stat.daoXinRanks == null) _stat.daoXinRanks = new Dictionary<int, int>();
                int original;
                bool existed = _stat.daoXinRanks.TryGetValue(id, out original);
                RankEntryBackup record = new RankEntryBackup();
                record.CharId = id;
                record.Existed = existed;
                record.Original = original;
                _rankEntries.Add(record);
                _stat.daoXinRanks[id] = target;
            }
        }

        /// <summary>
        /// The game may overwrite some fields in-place (e.g. after a refresh).
        /// Treat any value that is not our fake target as a new genuine value,
        /// update its saved original, then put the fake value back.
        /// </summary>
        void Reapply()
        {
            if (_stat == null) return;
            if (_targetRank >= 0)
            {
                if (_stat.rankScore != _targetRank) _originalRankScore = _stat.rankScore;
                if (_stat.bestRankScore != _targetRank) _originalBestRankScore = _stat.bestRankScore;
                _stat.rankScore = _targetRank;
                _stat.bestRankScore = _targetRank;

                for (int i = 0; i < _rankModes.Count; i++)
                {
                    ModeRankBackup b = _rankModes[i];
                    if (b.Mode == null) continue;
                    if (b.Mode.rankScore != _targetRank) b.OriginalRank = b.Mode.rankScore;
                    if (b.Mode.bestRankScore != _targetRank) b.OriginalBest = b.Mode.bestRankScore;
                    b.Mode.rankScore = _targetRank;
                    b.Mode.bestRankScore = _targetRank;
                }
            }

            if (_rankEntries.Count > 0 && _stat.daoXinRanks == null)
                _stat.daoXinRanks = new Dictionary<int, int>();
            for (int i = 0; i < _rankEntries.Count; i++)
            {
                RankEntryBackup b = _rankEntries[i];
                int current;
                bool exists = _stat.daoXinRanks.TryGetValue(b.CharId, out current);
                int target = TargetDao(b.CharId);
                if (target < 0) continue;
                if (!exists || current != target)
                {
                    b.Existed = exists;
                    b.Original = exists ? current : 0;
                }
                _stat.daoXinRanks[b.CharId] = target;
            }

            for (int i = 0; i < _daoModes.Count; i++)
            {
                ModeDaoBackup mb = _daoModes[i];
                if (mb.Mode == null) continue;
                if (mb.Mode.charStatMap == null) mb.Mode.charStatMap = new Dictionary<int, CharacterStat>();
                for (int j = 0; j < mb.Chars.Count; j++)
                {
                    CharBackup cb = mb.Chars[j];
                    CharacterStat cs;
                    bool exists = mb.Mode.charStatMap.TryGetValue(cb.CharId, out cs);
                    if (!exists || cs == null)
                    {
                        cb.Existed = exists;
                        cb.OriginalObject = cs;
                        cb.OriginalRank = 0;
                        cb.OriginalBest = 0;
                        cs = new CharacterStat();
                        cs.id = cb.CharId;
                        mb.Mode.charStatMap[cb.CharId] = cs;
                    }
                    int target = TargetDao(cb.CharId);
                    if (target < 0) continue;
                    if (cs.daoXinRankScore != target) cb.OriginalRank = cs.daoXinRankScore;
                    if (cs.bestDaoXinRankScore != target) cb.OriginalBest = cs.bestDaoXinRankScore;
                    cs.daoXinRankScore = target;
                    cs.bestDaoXinRankScore = target;
                }
            }
        }

        void Restore()
        {
            if (_stat == null) return;

            if (_targetRank >= 0)
            {
                for (int i = 0; i < _rankModes.Count; i++)
                {
                    ModeRankBackup b = _rankModes[i];
                    if (b.Mode == null) continue;
                    if (b.Mode.rankScore == _targetRank) b.Mode.rankScore = b.OriginalRank;
                    if (b.Mode.bestRankScore == _targetRank) b.Mode.bestRankScore = b.OriginalBest;
                }

                if (_stat.rankScore == _targetRank) _stat.rankScore = _originalRankScore;
                if (_stat.bestRankScore == _targetRank) _stat.bestRankScore = _originalBestRankScore;
            }

            if (_stat.daoXinRanks != null)
            {
                for (int i = 0; i < _rankEntries.Count; i++)
                {
                    RankEntryBackup b = _rankEntries[i];
                    int current;
                    int target = TargetDao(b.CharId);
                    if (target < 0 || !_stat.daoXinRanks.TryGetValue(b.CharId, out current) || current != target) continue;
                    if (b.Existed) _stat.daoXinRanks[b.CharId] = b.Original;
                    else _stat.daoXinRanks.Remove(b.CharId);
                }
            }

            for (int i = 0; i < _daoModes.Count; i++)
            {
                ModeDaoBackup mb = _daoModes[i];
                if (mb.Mode == null || mb.Mode.charStatMap == null) continue;
                for (int j = 0; j < mb.Chars.Count; j++)
                {
                    CharBackup cb = mb.Chars[j];
                    CharacterStat current;
                    if (!mb.Mode.charStatMap.TryGetValue(cb.CharId, out current) || current == null) continue;
                    int target = TargetDao(cb.CharId);
                    if (target < 0) continue;
                    bool rankSame = current.daoXinRankScore == target;
                    bool bestSame = current.bestDaoXinRankScore == target;
                    if (cb.Existed && cb.OriginalObject != null)
                    {
                        if (rankSame) current.daoXinRankScore = cb.OriginalRank;
                        if (bestSame) current.bestDaoXinRankScore = cb.OriginalBest;
                    }
                    else if (rankSame && bestSame)
                    {
                        if (cb.Existed) mb.Mode.charStatMap[cb.CharId] = cb.OriginalObject;
                        else mb.Mode.charStatMap.Remove(cb.CharId);
                    }
                }
            }
        }

        void CollectedCharIds()
        {
            _charIds.Clear();
            try
            {
                List<CharacterConfig> configs = ConfigManager.characterConfigs;
                if (configs != null)
                {
                    for (int i = 0; i < configs.Count; i++)
                        if (configs[i] != null) AddCharId(configs[i].id);
                }
            }
            catch (Exception)
            {
            }

            try
            {
                if (GameDataManager.gameData != null && GameDataManager.gameData.showcaseCharIds != null)
                {
                    for (int i = 0; i < GameDataManager.gameData.showcaseCharIds.Count; i++)
                        AddCharId(GameDataManager.gameData.showcaseCharIds[i]);
                }
            }
            catch (Exception)
            {
            }

            try
            {
                if (GameClientUtil.selfCustomProfile != null) AddCharId(GameClientUtil.selfCustomProfile.characterId);
            }
            catch (Exception)
            {
            }

            if (_stat.daoXinRanks != null)
                foreach (KeyValuePair<int, int> pair in _stat.daoXinRanks) AddCharId(pair.Key);
            if (_stat.daoXinTotalStat != null && _stat.daoXinTotalStat.charStatMap != null)
                foreach (KeyValuePair<int, CharacterStat> pair in _stat.daoXinTotalStat.charStatMap) AddCharId(pair.Key);
            if (_stat.daoXinSeasonStats != null)
            {
                foreach (KeyValuePair<int, ModeStat> season in _stat.daoXinSeasonStats)
                {
                    if (season.Value == null || season.Value.charStatMap == null) continue;
                    foreach (KeyValuePair<int, CharacterStat> pair in season.Value.charStatMap) AddCharId(pair.Key);
                }
            }
        }

        void AddCharId(int id)
        {
            if (id <= 0) return;
            for (int i = 0; i < _charIds.Count; i++) if (_charIds[i] == id) return;
            _charIds.Add(id);
        }
    }
}
#endif
