namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using SabberStoneCore.Enums;

    // How the network knows a card: only by features read from what is printed on it (type, cost, stats, keywords, words
    // and numbers of its text), and for some cards by one feature of their own ("card:<id>"). A new card is therefore
    // described like all others. The network knows a feature by its place in its own list of words.
    // Any change here changes what the network sees: it has to be trained again, or shown to play the same.
    internal static class CardWords
    {
        private static readonly string[] Triggers =
        {
            "battlecry", "deathrattle", "combo", "inspire", "overkill", "secret", "quest", "at the end of",
            "at the start of", "whenever", "after", "choose one", "start of game", "while", "if", "your", "echo",
        };
        private static readonly string[] Verbs =
        {
            "deal", "draw", "summon", "destroy", "give", "gain", "restore", "add", "discover", "return", "freeze",
            "silence", "copy", "shuffle", "equip", "transform", "take control", "cost", "discard", "cast", "recruit",
            "adapt", "set", "swap", "have", "replace", "put", "resurrect", "attack",
        };
        // Those that came later. They stand apart because the first lists are matched in a different way ("get").
        private static readonly string[] NewTriggers =
        {
            "outcast", "herald", "imbue", "kindred", "rewind", "shatter", "colossal", "dark gift", "prepare",
            "spellburst", "frenzy", "corrupt", "tradeable", "forge", "excavate", "finale", "honorable kill",
        };
        private static readonly string[] NewVerbs =
            { "get", "costs", "resummon", "spend", "fill", "trigger", "refresh", "steal", "reduce" };

        // Per card of the simulator: the places of its features in `words`, in order. Card 0 is a hidden card.
        internal static int[][] Features(IReadOnlyList<string> words)
        {
            var place = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < words.Count; i++) place.Add(words[i], i);
            var all = new int[Db.Known][];
            for (int card = 0; card < all.Length; card++)
            {
                var told = card == 0 ? new[] { "hidden" } : Describe(Db.D[card]);
                all[card] = told.Distinct().Where(place.ContainsKey).Select(w => place[w]).OrderBy(i => i).ToArray();
            }
            return all;
        }

        internal static IEnumerable<string> Describe(Def d)
        {
            if (d.id < C.Ids.Length || d.Type != Def.ENCH) yield return "card:" + d.Id;
            foreach (string w in Printed(d)) yield return w;
            string text = Plain(d.Text).Replace("$", "").Replace("#", "").Replace("@", " ").Replace("(", " ")
                .Replace(")", " ").Replace('_', ' ');
            foreach (string w in Numbers(text)) yield return w;
            foreach (string w in Sentences(text)) yield return w;
            foreach (string w in NewSentences(text)) yield return w;
        }

        private static IEnumerable<string> Scale(string name, int value, int top)
        {
            yield return name + "=0+";
            for (int k = 1; k <= Math.Min(value, top); k++) yield return name + ">=" + k;
        }

        private static IEnumerable<string> Printed(Def d)
        {
            yield return "type:" + d.Type;
            for (int c = 1; c <= 14; c++) if ((d.Classes >> c & 1) != 0) yield return "class:" + c;
            const int most = 1 << Db.MURLOC | 1 << Db.DEMON | 1 << Db.MECH | 1 << Db.BEAST | 1 << Db.DRAGON;
            if ((d.Races & most) == most) yield return "race:26";      // all types
            else for (int k = 0; k < 31; k++) if ((d.Races >> k & 1) != 0) yield return "race:" + k;
            if (d.School != 0) yield return "school:" + d.School;
            foreach (string w in Scale("cost", d.Cost, 10)) yield return w;
            if (d.Cost > 10) yield return "cost>10";
            if (d.Type == Def.MINION || d.Type == Def.WEAPON || d.Type == Def.LOCATION)
            {
                foreach (string w in Scale("attack" + d.Type, d.Atk, 12)) yield return w;
                foreach (string w in Scale("health" + d.Type, d.Hp, 12)) yield return w;
            }
            for (int k = 0; k < 40; k++)
                if ((d.Keys >> k & 1) != 0)
                    yield return k < 8 ? "key:" + k : 1UL << k == Db.RUSH ? "key:20"
                        : 1UL << k == Db.CANTATTACK ? "noattack" : "key':" + k;
            if (d.Secret) yield return "secret";
            if (d.Quest) yield return "quest";
            if (d.ChooseOne) yield return "chooseone";
            if (d.HasCry) yield return "battlecry";
            if (d.HasRattle) yield return "deathrattle";
            if (d.HasCombo) yield return "combo";
            if (d.Outcast) yield return "outcast";
            if (d.Tradeable) yield return "tradeable";
            if (d.Prepare) yield return "prepare";
            if (d.Rewinds > 0) yield return "rewind";
            if (d.Discovers) yield return "asks";
            if (d.Pay != 0) yield return "pays:" + d.Pay;
            if (d.Limbs != null) yield return "colossal";
            if (d.Dormant != 0) yield return "dormant";
            if (d.Half1 != 0) yield return "shatter";
            if (d.Legendary) yield return "legendary";
            if (d.SpellPower > 0) yield return "spelldamage";
            if (d.Overload > 0) foreach (string w in Scale("overload", d.Overload, 5)) yield return w;
            for (int k = 0; k < 6; k++) if ((d.Aim >> k & 1) != 0) yield return "aim:" + k;
            if ((d.Aim & Def.Locations) != 0) yield return "aim:locations";
            if (d.Aim != 0) foreach (var need in d.Reqs) if (Filter(need.Item1) is var f && f > 0) yield return "filter:" + f;
        }

        private static int Filter(PlayReq need)
        {
            switch (need)
            {
                case PlayReq.REQ_TARGET_MAX_ATTACK: return 1;
                case PlayReq.REQ_TARGET_MIN_ATTACK: return 2;
                case PlayReq.REQ_TARGET_WITH_RACE: return 3;
                case PlayReq.REQ_DAMAGED_TARGET: return 4;
                case PlayReq.REQ_UNDAMAGED_TARGET: return 5;
                case PlayReq.REQ_MUST_TARGET_TAUNTER: return 6;
                case PlayReq.REQ_TARGET_WITH_DEATHRATTLE: return 7;
                case PlayReq.REQ_STEALTHED_TARGET: return 8;
                case PlayReq.REQ_FROZEN_TARGET: return 9;
                case PlayReq.REQ_LEGENDARY_TARGET: return 10;
                default: return 0;
            }
        }

        // Small letters, no marks.
        private static string Plain(string text) => Regex.Replace(text, "<[^>]*>|\\[x\\]|\\$", "").Replace('\u00A0', ' ')
            .Replace("  ", " ").Replace("  ", " ").ToLowerInvariant();

        // The numbers, by what they count.
        private static readonly KeyValuePair<Regex, Func<Match, IEnumerable<string>>>[] Counted =
        {
            Count("deal (\\d+)", m => Scale("n:deal", Number(m, 1), 12)),
            Count("restore (\\d+)", m => Scale("n:restore", Number(m, 1), 12)),
            Count("(\\d+) armor", m => Scale("n:armor", Number(m, 1), 12)),
            Count("\\+(\\d+) attack", m => Scale("n:+attack", Number(m, 1), 8)),
            Count("\\+(\\d+) health", m => Scale("n:+health", Number(m, 1), 8)),
            Count("\\+(\\d+)/\\+(\\d+)", m => Scale("n:+attack", Number(m, 1), 8).Concat(Scale("n:+health", Number(m, 2), 8))),
            Count("(?<!\\+)\\b(\\d+)/(\\d+)",
                m => Scale("n:token attack", Number(m, 1), 10).Concat(Scale("n:token health", Number(m, 2), 10))),
            Count("draw (\\d+|two|three)", m => Scale("n:draw", Number(m, 1), 5)),
            Count("(\\d+) (less|more)", m => Scale("n:" + m.Groups[2].Value, Number(m, 1), 5)),
            Count("summon (two|three|four|five|seven|\\d+)", m => new[] { "n:summon many" }),
        };

        private static KeyValuePair<Regex, Func<Match, IEnumerable<string>>> Count(string pattern,
            Func<Match, IEnumerable<string>> told)
            => new KeyValuePair<Regex, Func<Match, IEnumerable<string>>>(new Regex(pattern), told);

        private static int Number(Match m, int group)
        {
            string text = m.Groups[group].Value;
            return text == "two" ? 2 : text == "three" ? 3 : int.Parse(text);
        }

        private static IEnumerable<string> Numbers(string text)
        {
            foreach (var kind in Counted)
                foreach (Match m in kind.Key.Matches(text))
                    foreach (string w in kind.Value(m)) yield return w;
        }

        private static string[] Words(string sentence) => Regex.Matches(Regex.Replace(sentence, "\\d+", "#"),
            "[a-z'#+/]+").Cast<Match>().Select(m => m.Value).ToArray();

        private static bool Has(string sentence, string start) => sentence.IndexOf(" " + start, StringComparison.Ordinal) >= 0;

        // The words, neighbouring words, and in each sentence what sets off what.
        private static IEnumerable<string> Sentences(string text)
        {
            foreach (string sentence in Regex.Split(text, "[.;!]"))
            {
                var words = Words(sentence);
                if (words.Length == 0) continue;
                for (int k = 0; k < words.Length; k++)
                {
                    yield return "w:" + words[k];
                    if (k > 0) yield return "b:" + words[k - 1] + " " + words[k];
                }
                string all = " " + string.Join(" ", words) + " ";
                bool any = false;
                foreach (string a in Triggers)
                    if (Has(all, a))
                    {
                        any = true;
                        foreach (string b in Verbs) if (Has(all, b)) yield return "s:" + a + "|" + b;
                    }
                if (!any) foreach (string b in Verbs) if (Has(all, b)) yield return "s:|" + b;
            }
        }

        private static IEnumerable<string> NewSentences(string text)
        {
            foreach (string sentence in Regex.Split(text, "[.;!]"))
            {
                string all = " " + string.Join(" ", Words(sentence)) + " ";
                // "Get a card" is what older texts call "add a card to your hand".
                bool any = false, get = Has(all, "get ");
                foreach (string a in Triggers)
                    if (Has(all, a))
                    {
                        any = true;
                        if (get) yield return "s:" + a + "|add";
                        foreach (string b in NewVerbs) if (Has(all, b)) yield return "s:" + a + "|" + b;
                    }
                if (!any)
                {
                    if (get) yield return "s:|add";
                    foreach (string b in NewVerbs) if (Has(all, b)) yield return "s:|" + b;
                }
                foreach (string a in NewTriggers)
                    if (Has(all, a))
                        foreach (string b in Verbs.Concat(NewVerbs)) if (Has(all, b)) yield return "s:" + a + "|" + b;
            }
        }
    }
}
