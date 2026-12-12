using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 書いた文字（もじっこ）1 つぶんの記録。persistentDataPath/mojimoji/chars/{id}.json に保存する。
    /// </summary>
    [Serializable]
    public class MojiRecord
    {
        public string id;
        /// <summary>文字（「あ」「木」「林」など）</summary>
        public string ch;
        public string category;
        /// <summary>よみ（ひらがな）。マイクで入れた声は voices/{id}.wav</summary>
        public string reading;
        public string authorId;
        public string authorName;
        /// <summary>書いた日時（UTC の Unix ミリ秒）</summary>
        public long createdAt;
        /// <summary>お手本との近似率（0〜1）</summary>
        public float score;
        public List<StrokeSave> strokes = new List<StrokeSave>();
        public bool hasVoice;
        /// <summary>せいかく・うごきを決めるたね</summary>
        public int seed;
        /// <summary>がったいでうまれた文字なら、もとの文字の id（わかれると、もどる）</summary>
        public List<string> parts = new List<string>();
        /// <summary>がったいして、ほかの文字の中にいるなら、その id（牧場には出ない）</summary>
        public string mergedInto;
        /// <summary>なかよし（あいさつした相手と回数）</summary>
        public List<string> friendIds = new List<string>();
        public List<int> friendCounts = new List<int>();
        public int greetings;
        public int snacks;
        /// <summary>したことのある わざ（MojiActions の id）</summary>
        public List<string> moves = new List<string>();

        public MojiCategory Category => MojiCatalog.ParseCategory(string.IsNullOrEmpty(category) ? "combined" : category);
        public bool IsCombined => parts != null && parts.Count > 0;
        public bool IsActive => string.IsNullOrEmpty(mergedInto);

        public DateTime CreatedLocal => DateTimeOffset.FromUnixTimeMilliseconds(createdAt).LocalDateTime;

        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static string NewId()
        {
            return DateTime.UtcNow.ToString("yyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        public static MojiRecord Create(string ch, MojiCategory cat, string reading, Drawing d, float score, string authorId, string authorName)
        {
            var r = new MojiRecord
            {
                id = NewId(),
                ch = ch,
                category = MojiCatalog.CategoryKey(cat),
                reading = reading,
                authorId = authorId,
                authorName = authorName,
                createdAt = NowMs(),
                score = score,
                seed = UnityEngine.Random.Range(1, int.MaxValue),
            };
            r.SetDrawing(d);
            return r;
        }

        public void SetDrawing(Drawing d)
        {
            strokes = new List<StrokeSave>();
            foreach (var s in d.Strokes) strokes.Add(StrokeSave.From(s));
        }

        public Drawing ToDrawing()
        {
            var list = new List<Stroke>();
            if (strokes != null)
                foreach (var s in strokes) list.Add(s.ToStroke());
            return new Drawing(list);
        }

        public int FriendCount(string otherId)
        {
            int i = friendIds.IndexOf(otherId);
            return i >= 0 ? friendCounts[i] : 0;
        }

        public void AddFriend(string otherId)
        {
            int i = friendIds.IndexOf(otherId);
            if (i >= 0) friendCounts[i]++;
            else
            {
                friendIds.Add(otherId);
                friendCounts.Add(1);
            }
            greetings++;
        }

        /// <summary>いちばんなかよしの相手の id（いなければ null）</summary>
        public string BestFriend()
        {
            int best = -1, bi = -1;
            for (int i = 0; i < friendIds.Count; i++)
                if (friendCounts[i] > best) { best = friendCounts[i]; bi = i; }
            return bi >= 0 ? friendIds[bi] : null;
        }

        public string DateLabel()
        {
            var t = CreatedLocal;
            return $"{t.Year}ねん {t.Month}がつ {t.Day}にち";
        }
    }

    /// <summary>書く人（かぞく）。名前は、おうちのひとが設定で入れる</summary>
    [Serializable]
    public class AuthorInfo
    {
        public string id;
        public string name;
        public int color;
    }

    /// <summary>設定（おうちのひと用）。persistentDataPath/mojimoji/settings.json</summary>
    [Serializable]
    public class AppSettings
    {
        /// <summary>0: 漢字はロック / 1: 1 ねんせい / 2: 2 ねんせい まで</summary>
        public int kanjiLevel = 0;
        /// <summary>立体になる近似率（ふつう 0.3）</summary>
        public float threshold = 0.3f;
        /// <summary>お手本のこさ（0〜1）</summary>
        public float templateAlpha = 0.5f;
        public bool bgm = true;
        /// <summary>録音した こえの 再生の大きさ（VoiceGains の番号）</summary>
        public int voiceVolume = 2;
        public bool se = true;
        public bool speech = true;
        public bool autoMerge = true;
        public bool showPercent = true;
        public int maxOnField = 100;
        public string fieldId = "ranch";
        public string lastAuthorId;
        public List<AuthorInfo> authors = new List<AuthorInfo>();

        public static readonly float[] ThresholdChoices = { 0.2f, 0.3f, 0.45f };
        /// <summary>まきばに でる かず の えらびかた（のこりは こやで おやすみ）</summary>
        public static readonly int[] FieldCounts = { 50, 100, 150, 200 };
        public static readonly float[] VoiceGains = { 0.6f, 1f, 1.6f, 2.4f };
        public static readonly string[] VoiceLabels = { "ちいさめ", "ふつう", "おおきい", "とても おおきい" };
        public float VoiceGain => VoiceGains[Mathf.Clamp(voiceVolume, 0, VoiceGains.Length - 1)];
        public static readonly string[] ThresholdLabels = { "やさしい", "ふつう", "きびしい" };

        public AuthorInfo FindAuthor(string id)
        {
            foreach (var a in authors) if (a.id == id) return a;
            return null;
        }

        public void EnsureDefaults()
        {
            if (authors == null) authors = new List<AuthorInfo>();
            if (authors.Count == 0) authors.Add(new AuthorInfo { id = "a1", name = "わたし", color = 0 });
            if (FindAuthor(lastAuthorId) == null) lastAuthorId = authors[0].id;
            threshold = Mathf.Clamp(threshold, 0.05f, 0.95f);
            templateAlpha = Mathf.Clamp01(templateAlpha);
            kanjiLevel = Mathf.Clamp(kanjiLevel, 0, 2);
            voiceVolume = Mathf.Clamp(voiceVolume, 0, VoiceGains.Length - 1);
            // まえの えらびかた（20・40・60）は、ふえた ぶん 2.5 ばい（50・100・150）に
            if (maxOnField == 20 || maxOnField == 40 || maxOnField == 60) maxOnField = maxOnField * 5 / 2;
            maxOnField = SnapFieldCount(maxOnField);
            if (string.IsNullOrEmpty(fieldId)) fieldId = "ranch";
        }

        /// <summary>えらびかた の どれかに そろえる（あいだの 数は 1 つ 上へ）</summary>
        public static int SnapFieldCount(int n)
        {
            foreach (var c in FieldCounts)
                if (n <= c) return c;
            return FieldCounts[FieldCounts.Length - 1];
        }

        public string NewAuthorId()
        {
            int n = 1;
            while (FindAuthor("a" + n) != null) n++;
            return "a" + n;
        }
    }
}
