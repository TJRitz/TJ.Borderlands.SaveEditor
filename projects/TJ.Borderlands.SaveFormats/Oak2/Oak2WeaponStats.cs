/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 weapon name derivation and card stats,
 * reimplemented by TJ's editor from in-game data values
 * (see Oak2StatData.cs for source and credit; data values
 * only, no third-party program code).
 *
 * How a generated weapon name is built here:
 *   licensed-part prefix (Oak2PartNames, monokrome BSD
 *   tables) + stat prefix + barrel title.
 * The stat prefix comes from the parts' stat points: points
 * per stat are summed, scaled by rarity, the stat's scalar
 * and the manufacturer multiplier into a ratio, and the
 * strategy table for the weapon root picks the word whose
 * first/second thresholds the ratios cross (single = one
 * stat past its first threshold, double = one stat past its
 * second, combination = two stats past their firsts;
 * highest priority wins). A named legendary/pearl rarity
 * component suppresses both prefixes and the component
 * name is the whole name, matching the game.
 *
 * Validation: run against the 229 named serials in
 * SuperExboom's embedded catalog (94 current + 98 history
 * + 37 presets); see the implementation report for the
 * exact match counts. Where the data cannot prove a word,
 * it stays blank rather than guessed.
 */

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>One computed Borderlands 4 card stat line.</summary>
    public sealed class Oak2CardStat
    {
        public string Label { get; set; }
        public string Value { get; set; }
        public string Detail { get; set; }
    }

    public static class Oak2WeaponStats
    {
        private static readonly Dictionary<long, string> ManufacturerKeys =
            new Dictionary<long, string>
        {
            { 2, "daedalus" }, { 3, "jakobs" }, { 4, "order" },
            { 5, "tediore" }, { 6, "torgue" }, { 7, "borg" },
            { 8, "daedalus" }, { 9, "jakobs" }, { 10, "maliwan" },
            { 11, "tediore" }, { 12, "torgue" }, { 13, "daedalus" },
            { 14, "tediore" }, { 15, "order" }, { 16, "vladof" },
            { 17, "torgue" }, { 18, "vladof" }, { 19, "borg" },
            { 20, "daedalus" }, { 21, "maliwan" }, { 22, "vladof" },
            { 23, "borg" }, { 24, "jakobs" }, { 25, "maliwan" },
            { 26, "order" }, { 27, "jakobs" },
        };

        public static bool IsWeaponRoot(long category)
        {
            return ManufacturerKeys.ContainsKey(category);
        }

        private static Dictionary<string, double> ParsePairs(string text)
        {
            var result = new Dictionary<string, double>();
            if (string.IsNullOrEmpty(text) == true)
            {
                return result;
            }
            foreach (var pair in text.Split(';'))
            {
                var eq = pair.IndexOf('=');
                double value;
                if (eq > 0 && double.TryParse(
                        pair.Substring(eq + 1),
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture, out value))
                {
                    result[pair.Substring(0, eq)] = value;
                }
            }
            return result;
        }

        /// <summary>Stat points summed over the item's parts.</summary>
        public static Dictionary<string, double> StatPoints(
            long category, List<Oak2ItemPart> parts)
        {
            var points = new Dictionary<string, double>();
            if (parts == null)
            {
                return points;
            }
            foreach (var part in parts)
            {
                string text;
                if (Oak2StatData.PartPoints.TryGetValue(
                        category + ":" + part.PartId, out text) == false)
                {
                    continue;
                }
                foreach (var pair in ParsePairs(text))
                {
                    double existing;
                    points.TryGetValue(pair.Key, out existing);
                    points[pair.Key] = existing + pair.Value;
                }
            }
            return points;
        }

        /// <summary>
        /// Stat ratios: 1.0 is the unmodified base. Points are
        /// scaled by rarity, the stat scalar and the
        /// manufacturer multiplier; inverted stats (reload
        /// time, spread, zoom speed) move below 1.0 as their
        /// points grow, matching the strategy thresholds.
        /// </summary>
        public static Dictionary<string, double> StatRatios(
            long category, List<Oak2ItemPart> parts, string rarity)
        {
            var points = StatPoints(category, parts);
            double rarityScale = 1.0;
            if (rarity != null)
            {
                Oak2StatData.RarityScales.TryGetValue(
                    rarity, out rarityScale);
                if (rarityScale == 0)
                {
                    rarityScale = 1.0;
                }
            }
            string rootInfo;
            string manufacturer = null;
            string weaponType = null;
            if (Oak2StatData.Roots.TryGetValue(category, out rootInfo))
            {
                var fields = rootInfo.Split('|');
                manufacturer = fields[0];
                weaponType = fields.Length > 1
                    ? fields[1].ToLowerInvariant() : null;
            }
            // Part scale/add effects and the elemental
            // damage scalar, primary fire mode only (the
            // extractor already filtered by use mode).
            var scales = new Dictionary<string, double>();
            var adds = new Dictionary<string, double>();
            if (parts != null)
            {
                foreach (var part in parts)
                {
                    string key = category + ":" + part.PartId;
                    string text;
                    if (Oak2StatData.PartEffects.TryGetValue(
                            key, out text))
                    {
                        foreach (var entry in text.Split(';'))
                        {
                            var eq = entry.IndexOf('=');
                            double value;
                            if (eq < 3 || double.TryParse(
                                    entry.Substring(eq + 1),
                                    NumberStyles.Float,
                                    CultureInfo.InvariantCulture,
                                    out value) == false)
                            {
                                continue;
                            }
                            var attr = entry.Substring(2, eq - 2);
                            if (entry[0] == 'S')
                            {
                                double existing;
                                scales.TryGetValue(attr, out existing);
                                scales[attr] = (existing == 0
                                    ? 1.0 : existing) * value;
                            }
                            else
                            {
                                double existing;
                                adds.TryGetValue(attr, out existing);
                                adds[attr] = existing + value;
                            }
                        }
                    }
                    double elemental;
                    if (Oak2StatData.ElementalScalars.TryGetValue(
                            key, out elemental))
                    {
                        double existing;
                        scales.TryGetValue("Damage", out existing);
                        scales["Damage"] = (existing == 0
                            ? 1.0 : existing) * elemental;
                    }
                }
            }
            string manInitText, typeInitText;
            var manInit = manufacturer != null &&
                Oak2StatData.ManufacturerInitializers.TryGetValue(
                    manufacturer, out manInitText)
                ? ParsePairs(manInitText)
                : new Dictionary<string, double>();
            var typeInit = weaponType != null &&
                Oak2StatData.TypeInitializers.TryGetValue(
                    weaponType, out typeInitText)
                ? ParsePairs(typeInitText)
                : new Dictionary<string, double>();
            var ratios = new Dictionary<string, double>();
            foreach (var pair in Oak2StatData.Stats)
            {
                double pts;
                points.TryGetValue(pair.Key, out pts);
                double multiplier = 1.0;
                if (manufacturer != null)
                {
                    pair.Value.ManufacturerMultipliers.TryGetValue(
                        manufacturer, out multiplier);
                    if (multiplier == 0)
                    {
                        multiplier = 1.0;
                    }
                }
                double delta = pts * rarityScale *
                    pair.Value.Scalar * multiplier;
                if (pair.Key == "CritDamage")
                {
                    // Critical damage is additive.
                    double manAdd, typeAdd, partAdd;
                    manInit.TryGetValue("CritDamage", out manAdd);
                    typeInit.TryGetValue("CritDamage", out typeAdd);
                    adds.TryGetValue("CritDamage", out partAdd);
                    ratios[pair.Key] = 1.0 + delta + manAdd +
                        typeAdd + partAdd;
                    continue;
                }
                double ratio = pair.Value.Invert == true
                    ? 1.0 - delta
                    : 1.0 + delta;
                double scale;
                if (scales.TryGetValue(pair.Key, out scale))
                {
                    ratio *= scale;
                }
                double init;
                if (manInit.TryGetValue(pair.Key, out init))
                {
                    ratio *= init;
                }
                if (typeInit.TryGetValue(pair.Key, out init))
                {
                    ratio *= init;
                }
                ratios[pair.Key] = ratio;
            }
            return ratios;
        }

        private static Dictionary<string, double[]> Thresholds(long category)
        {
            var result = new Dictionary<string, double[]>();
            Oak2StatData.Strategy strategy;
            if (Oak2StatData.Strategies.TryGetValue(
                    category, out strategy) == false)
            {
                return result;
            }
            foreach (var entry in strategy.Thresholds.Split(';'))
            {
                var fields = entry.Split(':');
                double first, second;
                if (fields.Length == 3 &&
                    double.TryParse(fields[1], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out first) &&
                    double.TryParse(fields[2], NumberStyles.Float,
                        CultureInfo.InvariantCulture, out second))
                {
                    result[fields[0]] = new[] { first, second };
                }
            }
            return result;
        }

        private static bool Passes(
            Dictionary<string, double> ratios,
            Dictionary<string, double[]> thresholds,
            string attr, int level)
        {
            double[] pair;
            double ratio;
            if (thresholds.TryGetValue(attr, out pair) == false ||
                ratios.TryGetValue(attr, out ratio) == false)
            {
                return false;
            }
            double threshold = pair[level];
            return threshold < 1.0
                ? ratio <= threshold
                : ratio >= threshold;
        }

        /// <summary>
        /// The generated stat-prefix word for a weapon, or
        /// null when no stat crosses its threshold.
        /// </summary>
        public static string StatPrefix(
            long category, List<Oak2ItemPart> parts, string rarity)
        {
            Oak2StatData.Strategy strategy;
            if (Oak2StatData.Strategies.TryGetValue(
                    category, out strategy) == false)
            {
                return null;
            }
            var ratios = StatRatios(category, parts, rarity);
            var thresholds = Thresholds(category);
            string best = null;
            double bestPriority = double.MinValue;
            foreach (var row in strategy.Names)
            {
                var fields = row.Split('|');
                if (fields.Length != 4)
                {
                    continue;
                }
                var kind = fields[0];
                var attrs = fields[1].Split('+');
                bool ok;
                if (kind == "single")
                {
                    ok = Passes(ratios, thresholds, attrs[0], 0);
                }
                else if (kind == "double")
                {
                    ok = Passes(ratios, thresholds, attrs[0], 1);
                }
                else
                {
                    ok = attrs.Length == 2 &&
                        Passes(ratios, thresholds, attrs[0], 0) &&
                        Passes(ratios, thresholds, attrs[1], 0);
                }
                if (ok == false)
                {
                    continue;
                }
                double priority;
                double.TryParse(fields[2], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out priority);
                if (priority > bestPriority)
                {
                    best = fields[3];
                    bestPriority = priority;
                }
            }
            return best;
        }

        /// <summary>Barrel title word(s), or null.</summary>
        public static string Title(
            long category, List<Oak2ItemPart> parts)
        {
            if (parts == null)
            {
                return null;
            }
            foreach (var part in parts)
            {
                string title;
                if (Oak2StatData.BarrelTitles.TryGetValue(
                        category + ":" + part.PartId, out title))
                {
                    return title;
                }
            }
            return null;
        }

        // Rarity + named title from the rarity component
        // part, whichever slot it sits in.
        private static void RarityComponent(
            long category, List<Oak2ItemPart> parts,
            out string rarity, out string namedTitle)
        {
            rarity = null;
            namedTitle = null;
            if (parts == null)
            {
                return;
            }
            foreach (var part in parts)
            {
                string text;
                if (Oak2StatData.RarityComponents.TryGetValue(
                        category + ":" + part.PartId, out text) == false)
                {
                    continue;
                }
                var fields = text.Split('|');
                if (fields.Length == 2)
                {
                    if (fields[0].Length > 0)
                    {
                        rarity = fields[0];
                    }
                    if (fields[1].Length > 0)
                    {
                        namedTitle = fields[1];
                    }
                }
                if (rarity != null)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Full generated weapon name: licensed prefix +
        /// stat prefix + barrel title, or the named
        /// legendary/pearl name alone. Null when the data
        /// cannot prove a name.
        /// </summary>
        public static string FullName(
            long category, List<Oak2ItemPart> parts)
        {
            if (IsWeaponRoot(category) == false || parts == null)
            {
                return null;
            }
            string rarity, namedTitle;
            RarityComponent(category, parts, out rarity, out namedTitle);
            if (namedTitle != null)
            {
                return namedTitle;
            }
            var words = new List<string>();
            var licensed = Oak2PartNames.GeneratedName(category, parts);
            if (string.IsNullOrEmpty(licensed) == false)
            {
                words.Add(licensed.TrimStart('-'));
            }
            var stat = StatPrefix(category, parts, rarity);
            if (string.IsNullOrEmpty(stat) == false)
            {
                words.Add(stat);
            }
            var title = namedTitle ?? Title(category, parts);
            if (string.IsNullOrEmpty(title) == false)
            {
                words.Add(title);
            }
            return words.Count > 0
                ? string.Join(" ", words.ToArray())
                : null;
        }

        private static string Percent(double ratio)
        {
            double pct = (ratio - 1.0) * 100.0;
            return (pct >= 0 ? "+" : "") +
                pct.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// Computed card stat lines for a weapon: base
        /// values the parts carry (fire rate, magazine,
        /// spread) adjusted by the stat ratios, plus every
        /// stat the parts move, as a signed percent against
        /// the unmodified base. Absolute damage needs the
        /// level formula, which the extracted data does not
        /// fully resolve, so damage is shown as its ratio
        /// rather than an invented number.
        /// </summary>
        public static List<Oak2CardStat> CardStats(
            long category, List<Oak2ItemPart> parts, string rarity)
        {
            var lines = new List<Oak2CardStat>();
            if (IsWeaponRoot(category) == false || parts == null)
            {
                return lines;
            }
            string compRarity, namedTitle;
            RarityComponent(category, parts, out compRarity, out namedTitle);
            var ratios = StatRatios(
                category, parts, rarity ?? compRarity);

            var baseValues = new Dictionary<string, double>();
            foreach (var part in parts)
            {
                string text;
                if (Oak2StatData.PartBaseValues.TryGetValue(
                        category + ":" + part.PartId, out text) == false)
                {
                    continue;
                }
                foreach (var pair in ParsePairs(text))
                {
                    baseValues[pair.Key] = pair.Value;
                }
            }

            double fireRate;
            if (baseValues.TryGetValue("weapon_fire_rate", out fireRate))
            {
                double adjusted = fireRate * ratios["FireRate"];
                lines.Add(new Oak2CardStat
                {
                    Label = "Fire Rate",
                    Value = adjusted.ToString(
                        "0.00", CultureInfo.InvariantCulture) + "/s",
                    Detail = "Barrel base " +
                        fireRate.ToString("0.00",
                            CultureInfo.InvariantCulture) +
                        "/s, parts move it " + Percent(ratios["FireRate"]) + ".",
                });
            }
            double magazine;
            if (baseValues.TryGetValue(
                    "weapon_max_loaded_ammo", out magazine))
            {
                double adjusted = Math.Round(
                    magazine * ratios["MagSize"]);
                lines.Add(new Oak2CardStat
                {
                    Label = "Magazine",
                    Value = adjusted.ToString(
                        "0", CultureInfo.InvariantCulture),
                    Detail = "Magazine base " +
                        magazine.ToString("0",
                            CultureInfo.InvariantCulture) +
                        ", parts move it " + Percent(ratios["MagSize"]) + ".",
                });
            }

            var labels = new Dictionary<string, string>
            {
                { "Damage", "Damage" },
                { "CritDamage", "Critical Damage" },
                { "FireRate", "Fire Rate" },
                { "ReloadSpeed", "Reload Time" },
                { "MagSize", "Magazine Size" },
                { "Accuracy", "Spread" },
                { "ADSProficiency", "Zoom Speed" },
                { "ElementalPower", "Status Damage" },
                { "DamageRadius", "Splash Radius" },
            };
            foreach (var pair in labels)
            {
                double ratio;
                if (ratios.TryGetValue(pair.Key, out ratio) == false ||
                    Math.Abs(ratio - 1.0) < 0.001)
                {
                    continue;
                }
                if ((pair.Key == "FireRate" &&
                     baseValues.ContainsKey("weapon_fire_rate")) ||
                    (pair.Key == "MagSize" &&
                     baseValues.ContainsKey("weapon_max_loaded_ammo")))
                {
                    continue;
                }
                lines.Add(new Oak2CardStat
                {
                    Label = pair.Value,
                    Value = Percent(ratio),
                    Detail = "Against the unmodified base for this " +
                        "weapon, from its parts and rarity.",
                });
            }
            return lines;
        }
    }
}
