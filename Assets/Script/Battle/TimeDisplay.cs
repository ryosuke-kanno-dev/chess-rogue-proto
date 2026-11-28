using System;

namespace Chebyss.Battle
{
    /// <summary>ゲーム内の経過時間の表示用の文字列。MonoBehaviourに依存しない。</summary>
    public static class TimeDisplay
    {
        // 秒を切り捨てて、1時間未満は「m:ss」、1時間以上は「h:mm:ss」にする。負の値は0として扱う。
        public static string Format(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;

            long total = (long)Math.Floor(seconds);
            long hours = total / 3600;
            long minutes = (total % 3600) / 60;
            long secs = total % 60;

            if (hours >= 1) return $"{hours}:{minutes:00}:{secs:00}";
            return $"{minutes}:{secs:00}";
        }
    }
}
