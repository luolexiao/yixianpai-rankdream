using System.Collections.Generic;
using System.Globalization;
using Yx.ModSdk;

namespace YxRankDream
{
    /// <summary>
    /// 道尊体验卡：把本地显示的天梯分/道心分改为配置值，战绩行同步替换。
    /// 只改本地内存展示数据，不写服务器。
    /// </summary>
    public sealed class RankDreamMod : YxMod
    {
        ConfigEntry<int> _rankScore;
#if YX_GAME
        Dictionary<int, ConfigEntry<int>> _daoXinScores;
#endif

#if YX_GAME
        Game.RankDreamRuntime _runtime;
#endif

        public override void OnLoad(ModContext ctx)
        {
            _rankScore = ctx.Config.Bind(
                "general", "rankScore", ScoreRules.ShowOriginal,
                "本地显示的天梯分");
#if YX_GAME
            _daoXinScores = new Dictionary<int, ConfigEntry<int>>();
            try
            {
                List<Proto.CharacterConfig> chars = ConfigManager.characterConfigs;
                if (chars != null)
                {
                    for (int i = 0; i < chars.Count; i++)
                    {
                        Proto.CharacterConfig character = chars[i];
                        if (character == null || character.id <= 0) continue;
                        string key = "daoXinScore_" + character.id.ToString(CultureInfo.InvariantCulture);
                        string name = string.IsNullOrEmpty(character.name)
                            ? "角色 " + character.id.ToString(CultureInfo.InvariantCulture)
                            : character.name;
                        _daoXinScores[character.id] = ctx.Config.Bind(
                            "general", key, ScoreRules.ShowOriginal, name + "道心分");
                    }
                }
            }
            catch (System.Exception characterError)
            {
                ctx.Log.Warn("绑定角色道心分配置失败：" + characterError.Message);
            }
            if (_daoXinScores.Count == 0)
                ctx.Log.Warn("没有绑定到任何角色的道心分配置");
            _runtime = new Game.RankDreamRuntime(ctx, _rankScore, _daoXinScores);
            _runtime.Install();
#endif
            ctx.Log.Info(RankDreamMessages.ModName + " mod 已加载，SDK " + ctx.Versions.Sdk
                + "，游戏 " + ctx.Versions.Game);
        }

        public override void OnUpdate()
        {
#if YX_GAME
            if (_runtime != null) _runtime.Tick();
#endif
        }

        public override void OnDisable()
        {
#if YX_GAME
            if (_runtime != null)
            {
                _runtime.Dispose();
                _runtime = null;
            }
#endif
        }
    }
}
