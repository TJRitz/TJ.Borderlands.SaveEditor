// Item serial copy / paste codes (2026-12-24): one shareable
// text code per item for the games whose inventory panels had
// no Copy Code / Paste Code yet. Borderlands 2 and The
// Pre-Sequel already speak BL2(...)/BLOZ(...) in Backpack and
// Bank, so they are untouched; this helper covers the rest
// with the prefixes GameCodes already reserved:
//   BL3(...) / WL(...)  base64 of the exact Oak serial bytes
//   BL4(...)            base64 of the exact serial text
//                       (a bare @U... serial also pastes)
//   BL1(...)            base64 of the part-path record
//                       (Borderlands 1 has no serial; its
//                       items are part paths plus level,
//                       quality and quantity)
// Every paste is validated through the game's own codec
// before anything is added: a wrong-game, malformed,
// truncated or unresolvable code is refused with a plain
// reason and the save is never mutated.

using System;
using System.Text;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.Oak;
using TJ.Borderlands.SaveFormats.WillowOne;

namespace TJ.Borderlands.SaveEdit
{
    internal static class SerialShareCodes
    {
        public static string PrefixFor(GameKind game)
        {
            switch (game)
            {
                case GameKind.Borderlands1: return "BL1(";
                case GameKind.Borderlands3: return "BL3(";
                case GameKind.Wonderlands: return "WL(";
                case GameKind.Borderlands4: return "BL4(";
                default: return null;
            }
        }

        private static string Wrap(string prefix, byte[] payload)
        {
            return prefix +
                   Convert.ToBase64String(payload, Base64FormattingOptions.None) +
                   ")";
        }

        // Extracts and base64-decodes every code with the given
        // prefix in pasted text. Returns false with a plain
        // reason when the text holds no such code or a code
        // does not decode; callers add nothing then.
        private static bool TryUnwrap(
            string text, string prefix, out byte[][] payloads, out string error)
        {
            payloads = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                error = "The clipboard is empty.";
                return false;
            }

            var found = new System.Collections.Generic.List<byte[]>();
            int at = 0;
            while (true)
            {
                int start = text.IndexOf(prefix, at, StringComparison.Ordinal);
                if (start < 0)
                {
                    break;
                }

                int dataStart = start + prefix.Length;
                int end = text.IndexOf(')', dataStart);
                if (end < 0)
                {
                    error = "That code is truncated — it has no closing bracket.";
                    return false;
                }

                string data = text.Substring(dataStart, end - dataStart).Trim();
                try
                {
                    found.Add(Convert.FromBase64String(data));
                }
                catch (FormatException)
                {
                    error = "That code is damaged — its contents do not decode.";
                    return false;
                }

                at = end + 1;
            }

            if (found.Count == 0)
            {
                error = "No " + prefix + "...) code was found on the clipboard.";
                return false;
            }

            payloads = found.ToArray();
            return true;
        }

        // ---- Borderlands 3 / Wonderlands ----

        public static string MakeOakCode(GameKind game, byte[] serialBytes)
        {
            return Wrap(PrefixFor(game), serialBytes);
        }

        public static bool TryParseOakCodes(
            GameKind game, string text,
            out OakItemSerial[] items, out string error)
        {
            items = null;
            byte[][] payloads;
            if (TryUnwrap(text, PrefixFor(game), out payloads, out error) == false)
            {
                return false;
            }

            var parsed = new OakItemSerial[payloads.Length];
            for (int i = 0; i < payloads.Length; i++)
            {
                string reason;
                var item = OakSerialCodec.TryDecode(game, payloads[i], out reason);
                if (item == null)
                {
                    error = "That code was refused: " + reason + ".";
                    return false;
                }

                parsed[i] = item;
            }

            items = parsed;
            return true;
        }

        // ---- Borderlands 4 ----

        public static string MakeBl4Code(string serial)
        {
            return Wrap("BL4(", Encoding.UTF8.GetBytes((serial ?? string.Empty).Trim()));
        }

        public static bool TryParseBl4Codes(
            string text, out string[] serials, out string error)
        {
            serials = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                error = "The clipboard is empty.";
                return false;
            }

            var found = new System.Collections.Generic.List<string>();
            if (text.IndexOf("BL4(", StringComparison.Ordinal) >= 0)
            {
                byte[][] payloads;
                if (TryUnwrap(text, "BL4(", out payloads, out error) == false)
                {
                    return false;
                }

                foreach (var payload in payloads)
                {
                    found.Add(Encoding.UTF8.GetString(payload).Trim());
                }
            }
            else
            {
                // A bare serial pasted straight from the game
                // or a donation post works too, one per line.
                foreach (var line in text.Split(
                    new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("@U", StringComparison.Ordinal) == true)
                    {
                        found.Add(trimmed);
                    }
                }

                if (found.Count == 0)
                {
                    error = "No BL4(...) code or Borderlands 4 serial was " +
                            "found on the clipboard.";
                    return false;
                }
            }

            foreach (var serial in found)
            {
                string reason;
                if (Oak2Serial.TryValidate(serial, out reason) == false)
                {
                    error = "That serial was refused: " + reason + ".";
                    return false;
                }
            }

            serials = found.ToArray();
            return true;
        }

        // ---- Borderlands 1 ----

        // Record layout, one value per line: weapon/item,
        // ammo-or-quantity, quality, level index, then the
        // part paths in save order. Equip slot and junk /
        // favorite flags are the receiving save's business,
        // so a pasted item lands unequipped and unmarked.
        public static string MakeBl1Code(Bl1Object obj)
        {
            bool weapon = obj is Bl1Weapon;
            string[] parts = weapon == true
                ? ((Bl1Weapon)obj).Parts
                : ((Bl1Item)obj).Parts;
            var builder = new StringBuilder();
            builder.AppendLine(weapon == true ? "weapon" : "item");
            builder.AppendLine(obj.AmmoOrQuantity.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
            builder.AppendLine(obj.Quality.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
            builder.AppendLine(obj.LevelIndex.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
            foreach (var part in parts)
            {
                builder.AppendLine(part ?? "None");
            }

            return Wrap("BL1(", Encoding.UTF8.GetBytes(builder.ToString()));
        }

        public static bool TryParseBl1Codes(
            string text, out Bl1Object[] items, out string error)
        {
            items = null;
            byte[][] payloads;
            if (TryUnwrap(text, "BL1(", out payloads, out error) == false)
            {
                return false;
            }

            var parsed = new Bl1Object[payloads.Length];
            for (int i = 0; i < payloads.Length; i++)
            {
                Bl1Object item;
                if (TryParseBl1Record(payloads[i], out item, out error) == false)
                {
                    return false;
                }

                parsed[i] = item;
            }

            items = parsed;
            return true;
        }

        private static bool TryParseBl1Record(
            byte[] payload, out Bl1Object item, out string error)
        {
            item = null;
            error = null;
            string[] lines;
            try
            {
                lines = Encoding.UTF8.GetString(payload).Split(
                    new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            }
            catch (Exception)
            {
                error = "That code is damaged — its contents do not decode.";
                return false;
            }

            if (lines.Length < 4)
            {
                error = "That code is truncated.";
                return false;
            }

            bool weapon;
            if (lines[0] == "weapon")
            {
                weapon = true;
            }
            else if (lines[0] == "item")
            {
                weapon = false;
            }
            else
            {
                error = "That code is not a Borderlands 1 item code.";
                return false;
            }

            int expectedParts = weapon == true ? 14 : 9;
            if (lines.Length != 4 + expectedParts)
            {
                error = "That code is truncated — it carries " +
                        Math.Max(0, lines.Length - 4) + " of " +
                        expectedParts + " parts.";
                return false;
            }

            int ammo, quality, levelIndex;
            if (int.TryParse(lines[1], out ammo) == false ||
                int.TryParse(lines[2], out quality) == false ||
                int.TryParse(lines[3], out levelIndex) == false ||
                quality < 0 || quality > 5 || levelIndex < 0 || ammo < 0)
            {
                error = "That code carries values the game cannot store.";
                return false;
            }

            var parts = new string[expectedParts];
            for (int i = 0; i < expectedParts; i++)
            {
                var part = lines[4 + i].Trim();
                if (part.Length == 0)
                {
                    error = "That code carries an empty part slot.";
                    return false;
                }

                parts[i] = part;
            }

            Bl1Object obj = weapon == true
                ? (Bl1Object)new Bl1Weapon { Parts = parts }
                : new Bl1Item { Parts = parts };
            obj.AmmoOrQuantity = ammo;
            obj.Quality = quality;
            obj.LevelIndex = levelIndex;
            obj.EquipSlot = 0;
            obj.Junk = 0;
            obj.Locked = 0;
            item = obj;
            return true;
        }
    }
}
