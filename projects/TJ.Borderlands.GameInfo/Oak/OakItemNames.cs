// Plain names for Borderlands 3 / Wonderlands gear
// (2026-12-20). Asset paths are how the game files name
// things; players think in words like "Jakobs Grip" and
// "Carrier". These helpers turn a balance/part/generic-part
// asset path into that plain form: manufacturer and part
// type in words, variant kept, internal codes dropped.
// The names are derived from the asset names in Terry's own
// game data, so a unique keeps its unique name and a stock
// part reads as the part it is. They are not the game's
// generated prefix/suffix item names, and the UI says so.

using System;
using System.Collections.Generic;
using System.Text;

namespace TJ.Borderlands.GameInfo.Oak
{
    public static class OakItemNames
    {
        // Manufacturer codes used inside asset names.
        private static readonly Dictionary<string, string> ManufacturerCodes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ATL", "Atlas" }, { "Atlas", "Atlas" },
                { "COV", "Children Of The Vault" },
                { "DAL", "Dahl" }, { "DAHL", "Dahl" },
                { "HYP", "Hyperion" }, { "Hyperion", "Hyperion" },
                { "JAK", "Jakobs" }, { "Jakobs", "Jakobs" },
                { "MAL", "Maliwan" }, { "Maliwan", "Maliwan" },
                { "TED", "Tediore" }, { "Tediore", "Tediore" },
                { "TOR", "Torgue" }, { "Torgue", "Torgue" },
                { "VLA", "Vladof" }, { "Vladof", "Vladof" },
                { "ANS", "Anshin" }, { "Anshin", "Anshin" },
                { "PAN", "Pangolin" }, { "Pangolin", "Pangolin" },
                { "Blackpowder", "Blackpowder" },
                { "Feriore", "Feriore" }, { "Skulldugger", "Skulldugger" },
                { "Stoker", "Stoker" }, { "Swifft", "Swifft" },
                { "Hyperius", "Hyperius" },
            };

        // Weapon/item type codes used inside asset names.
        private static readonly Dictionary<string, string> TypeCodes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "AR", "Assault Rifle" }, { "PS", "Pistol" },
                { "SG", "Shotgun" }, { "SM", "SMG" }, { "SMG", "SMG" },
                { "SR", "Sniper Rifle" }, { "HW", "Heavy Weapon" },
                { "GM", "Grenade Mod" }, { "M", "Melee" },
                { "P", "Armor" },
            };

        // Abbreviations expanded to the word a player uses.
        private static readonly Dictionary<string, string> Expansions =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Ele", "Elemental" }, { "Corr", "Corrosive" },
                { "Mag", "Magazine" }, { "Acc", "Accessory" },
                { "Mat", "Material" }, { "Aug", "Augment" },
                { "LGD", "Legendary" }, { "Dmg", "Damage" }, { "Crit", "Critical" },
                { "Manu", "Manufacturer" }, { "WT", "Weapon Type" },
                { "ST", "Spell Type" }, { "SE", "Status Effect" },
                { "CD", "Cooldown" }, { "XP", "XP" },
                { "Roid", "Roid" }, { "Nova", "Nova" },
            };

        private static readonly HashSet<string> DropTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Part", "GPart", "Balance", "InvBal", "InvBalD",
                "InvData", "InventoryData", "ClassMod", "Artifact",
                "Shield", "Pauldron", "Melee", "SpellMod", "Amulet",
                "Ring", "Design", "Shared", "Unique", "Uniques",
                "Default", "Data", "C", "BPInvPart", "BPInvPartSet",
            };

        public static string AssetBaseName(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) == true)
            {
                return string.Empty;
            }

            int slash = assetPath.LastIndexOf('/');
            string name = slash >= 0 ? assetPath.Substring(slash + 1) : assetPath;
            int dot = name.IndexOf('.');
            if (dot > 0)
            {
                name = name.Substring(0, dot);
            }

            return name;
        }

        // "Balance_ATL_AR_Carrier" -> "Carrier",
        // "Balance_SM_TED_TenGallon" -> "Ten Gallon",
        // "InvBalD_GM_ToyGrenade" -> "Toy Grenade".
        // A stock balance keeps its rarity words:
        // "Balance_Amulets_01_Common" -> "Amulets Common".
        public static string BalancePlainName(string balancePath)
        {
            string plain = Humanize(AssetBaseName(balancePath), true);
            return plain.Length == 0 ? "Unknown Item" : plain;
        }

        // Manufacturer asset -> the name on the gun.
        public static string ManufacturerPlainName(string manufacturerPath)
        {
            string name = AssetBaseName(manufacturerPath);
            string mapped;
            if (ManufacturerCodes.TryGetValue(name, out mapped) == true)
            {
                return mapped;
            }

            string plain = Humanize(name, false);
            return plain.Length == 0 ? "Unknown Manufacturer" : plain;
        }

        // Part asset + its serial category -> plain part name.
        // The category carries the manufacturer for weapon
        // parts, so a Jakobs pistol grip reads "Jakobs Grip 01"
        // even though the asset name only carries codes.
        public static string PartPlainName(string categoryName, string partPath)
        {
            string plain = Humanize(AssetBaseName(partPath), true);
            string manufacturer = CategoryManufacturer(categoryName);
            if (manufacturer.Length > 0 &&
                plain.StartsWith(manufacturer, StringComparison.OrdinalIgnoreCase) == false)
            {
                plain = manufacturer + " " + plain;
            }

            return plain.Length == 0 ? "Unknown Part" : VariantSuffix(plain);
        }

        // "Axe Hilt 01" reads like the part is called One.
        // The number is only which variant of the part it is,
        // so say that: "Axe Hilt (Variant 1)".
        public static string VariantSuffix(string plain)
        {
            if (string.IsNullOrEmpty(plain) == true)
            {
                return plain;
            }

            int space = plain.LastIndexOf(' ');
            if (space <= 0)
            {
                return plain;
            }

            int variant;
            if (int.TryParse(plain.Substring(space + 1), out variant) == true)
            {
                return plain.Substring(0, space) +
                       " (Variant " + variant + ")";
            }

            return plain;
        }

        // Plain English: what this part does on the weapon,
        // from its slot and the words in its own asset name.
        // Exact numbers come from the weapon card where the
        // game's formulas are extracted; this sentence never
        // invents a number the data does not carry.
        public static string PartEffectText(string partPath)
        {
            string type = PartTypeName(partPath);
            string name = Humanize(AssetBaseName(partPath), true);
            string lower = name.ToLowerInvariant();
            var adds = new List<string>();
            if (lower.Contains("crit") == true) adds.Add("critical hit power");
            if (lower.Contains("damage") == true || lower.Contains("dmg") == true)
                adds.Add("damage");
            if (lower.Contains("accuracy") == true || lower.Contains("acc") == true)
                adds.Add("accuracy");
            if (lower.Contains("reload") == true) adds.Add("reload speed");
            if (lower.Contains("fire rate") == true || lower.Contains("firerate") == true)
                adds.Add("fire rate");
            if (lower.Contains("magazine") == true || lower.Contains("mag") == true)
                adds.Add("magazine size");
            if (lower.Contains("zoom") == true || lower.Contains("scope") == true)
                adds.Add("scope zoom");
            if (lower.Contains("elemental") == true || lower.Contains("element") == true)
                adds.Add("elemental damage");
            if (lower.Contains("shield") == true) adds.Add("shield strength");
            if (lower.Contains("health") == true) adds.Add("health");
            if (lower.Contains("cooldown") == true) adds.Add("cooldown speed");
            if (lower.Contains("melee") == true) adds.Add("melee damage");

            string role;
            switch (type)
            {
                case "Barrel": role = "Sets the barrel, so it drives damage, accuracy and how the gun fires."; break;
                case "Grip": role = "Sets the grip, so it drives handling, reload and magazine feel."; break;
                case "Body": role = "Sets the body, the core stats the rest of the gun builds on."; break;
                case "Magazine": role = "Sets the magazine, so it drives magazine size and reload."; break;
                case "Scope": role = "Sets the scope, so it drives zoom and aimed accuracy."; break;
                case "Stock": role = "Sets the stock, so it drives handling and recoil control."; break;
                case "Foregrip": role = "Adds a foregrip, so it drives handling and recoil control."; break;
                case "Underbarrel": role = "Adds the underbarrel, so it drives the alternate fire or attachment effect."; break;
                case "Accessory": role = "Adds an accessory effect on top of the base gun."; break;
                case "Elemental": role = "Sets the element, so it drives elemental damage and status effects."; break;
                case "Material": role = "Sets the material and rarity look, with its stat bonuses."; break;
                case "Rarity": role = "Sets the rarity tier and its stat bonuses."; break;
                case "Hilt": role = "Sets the hilt, so it drives melee damage and critical hits."; break;
                case "Blade": role = "Sets the blade, so it drives melee damage and attack speed."; break;
                case "Hammer": role = "Sets the hammer, so it drives melee damage and critical hits."; break;
                case "Augment": role = "Adds an augment effect on top of the base item."; break;
                default: role = "Adds this part's effect to the item."; break;
            }

            return adds.Count == 0
                ? role
                : role + " This one adds " + string.Join(", ", adds.ToArray()) + ".";
        }

        public static string GenericEffectText(string genericPath, bool wonderlands)
        {
            if (IsMayhemGenericPart(genericPath) == true)
            {
                return "Sets Mayhem level " + MayhemLevelOfGenericPart(genericPath) +
                       ", scaling enemy health and loot quality.";
            }

            string name = GenericPartPlainName(genericPath);
            return (wonderlands == true ? "Enchantment: " : "Anointment: ") +
                   name + ". It adds that bonus while its trigger is active; " +
                   "stacking copies stacks the bonus.";
        }

        // Anointment (BL3) / enchantment (Wonderlands) generic
        // part, plus the BL3 Mayhem generic parts.
        public static string GenericPartPlainName(string genericPath)
        {
            string name = AssetBaseName(genericPath);
            if (name.StartsWith("Part_WeaponMayhemLevel_", StringComparison.Ordinal) == true)
            {
                string level = name.Substring("Part_WeaponMayhemLevel_".Length);
                int value;
                return int.TryParse(level, out value) == true
                    ? "Mayhem " + value
                    : "Mayhem";
            }

            string plain = Humanize(name, true);
            return plain.Length == 0 ? "Unknown Anointment" : plain;
        }

        public static bool IsMayhemGenericPart(string genericPath)
        {
            return AssetBaseName(genericPath).StartsWith(
                "Part_WeaponMayhemLevel_", StringComparison.Ordinal);
        }

        public static int MayhemLevelOfGenericPart(string genericPath)
        {
            string name = AssetBaseName(genericPath);
            if (name.StartsWith("Part_WeaponMayhemLevel_", StringComparison.Ordinal) == false)
            {
                return 0;
            }

            int value;
            return int.TryParse(
                name.Substring("Part_WeaponMayhemLevel_".Length), out value) == true
                ? value
                : 0;
        }

        // The part's slot/type in words, for grouping pickers:
        // Barrel, Grip, Body, Magazine, Scope, Elemental,
        // Material, Rarity, Augment, and so on. Empty when the
        // asset name carries no known type word.
        public static string PartTypeName(string partPath)
        {
            string[] types =
            {
                "Barrel", "Grip", "Body", "Magazine", "Mag", "Scope",
                "Stock", "Foregrip", "Underbarrel", "Accessory", "Acc",
                "Elemental", "Element", "Ele", "Material", "Mat",
                "Rarity", "Augment", "Aug", "Behavior", "Manufacturer",
                "Hammer", "Starter", "Tracker", "TypeMod", "FiringMode",
                "Cast", "Blade", "Hilt", "HiltMod", "Base", "Ability",
                "Stats", "Stat", "Minor", "Major", "PlayerStat",
                "SpellEnhancement", "Enhancement", "Class", "Skill",
            };
            var tokens = SplitTokens(AssetBaseName(partPath));
            foreach (var token in tokens)
            {
                foreach (var type in types)
                {
                    if (string.Equals(token, type, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        string expanded;
                        return Expansions.TryGetValue(type, out expanded) == true
                            ? expanded
                            : TitleWord(type);
                    }
                }
            }

            // Folder names in the path carry the type for many
            // parts (Parts/Barrel/Barrel_01/...).
            if (string.IsNullOrEmpty(partPath) == false)
            {
                foreach (var segment in partPath.Split('/'))
                {
                    foreach (var type in types)
                    {
                        if (string.Equals(segment, type, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            string expanded;
                            return Expansions.TryGetValue(type, out expanded) == true
                                ? expanded
                                : TitleWord(type);
                        }
                    }
                }
            }

            return string.Empty;
        }

        private static string CategoryManufacturer(string categoryName)
        {
            if (string.IsNullOrEmpty(categoryName) == true)
            {
                return string.Empty;
            }

            foreach (var token in SplitTokens(categoryName))
            {
                string mapped;
                if (ManufacturerCodes.TryGetValue(token, out mapped) == true)
                {
                    return mapped;
                }
            }

            return string.Empty;
        }

        private static string Humanize(string assetName, bool dropCodes)
        {
            var words = new List<string>();
            foreach (var token in SplitTokens(assetName))
            {
                if (DropTokens.Contains(token) == true)
                {
                    continue;
                }

                if (dropCodes == true &&
                    (ManufacturerCodes.ContainsKey(token) == true ||
                     TypeCodes.ContainsKey(token) == true))
                {
                    continue;
                }

                string expanded;
                if (Expansions.TryGetValue(token, out expanded) == true)
                {
                    words.Add(expanded);
                    continue;
                }

                foreach (var word in SplitCamel(token))
                {
                    if (DropTokens.Contains(word) == true)
                    {
                        continue;
                    }

                    if (dropCodes == true &&
                        (ManufacturerCodes.ContainsKey(word) == true ||
                         TypeCodes.ContainsKey(word) == true))
                    {
                        continue;
                    }

                    string wordExpanded;
                    words.Add(Expansions.TryGetValue(word, out wordExpanded) == true
                        ? wordExpanded
                        : TitleWord(word));
                }
            }

            // A lone variant number with no words is not a name.
            bool anyWord = false;
            foreach (var word in words)
            {
                int ignored;
                if (int.TryParse(word, out ignored) == false)
                {
                    anyWord = true;
                }
            }

            return anyWord == true ? string.Join(" ", words.ToArray()) : string.Empty;
        }

        private static List<string> SplitTokens(string name)
        {
            var tokens = new List<string>();
            if (string.IsNullOrEmpty(name) == true)
            {
                return tokens;
            }

            foreach (var token in name.Split(new[] { '_', '-', ' ' },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                tokens.Add(token);
            }

            return tokens;
        }

        private static List<string> SplitCamel(string token)
        {
            var words = new List<string>();
            var current = new StringBuilder();
            for (int i = 0; i < token.Length; i++)
            {
                char c = token[i];
                if (i > 0 && char.IsUpper(c) == true &&
                    (char.IsLower(token[i - 1]) == true ||
                     (i + 1 < token.Length && char.IsLower(token[i + 1]) == true &&
                      char.IsUpper(token[i - 1]) == true)))
                {
                    words.Add(current.ToString());
                    current.Length = 0;
                }

                if (i > 0 && char.IsDigit(c) != char.IsDigit(token[i - 1]) &&
                    char.IsLetter(c) == true && char.IsDigit(token[i - 1]) == true)
                {
                    words.Add(current.ToString());
                    current.Length = 0;
                }

                current.Append(c);
            }

            if (current.Length > 0)
            {
                words.Add(current.ToString());
            }

            return words;
        }

        private static string TitleWord(string word)
        {
            if (word.Length == 0)
            {
                return word;
            }

            int ignored;
            if (int.TryParse(word, out ignored) == true)
            {
                return word;
            }

            // Keep short all-caps words that are real terms.
            if (word.Length <= 3 && word == word.ToUpperInvariant() &&
                word != word.ToLowerInvariant())
            {
                return word;
            }

            return char.ToUpperInvariant(word[0]) +
                   word.Substring(1).ToLowerInvariant();
        }
    }
}
