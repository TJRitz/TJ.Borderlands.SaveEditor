/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 (Oak2) YAML text-splice editing. The save
 * payload is YAML the game wrote in its own order, spacing
 * and quoting, and most of it is fields this editor does not
 * understand yet. So editing never parses and re-emits the
 * document: a splice replaces the value token on one line
 * and leaves every other byte — key order, trailing spaces,
 * CRLF, unknown blocks — exactly as stored. A field that is
 * not present is never invented; the caller shows it as
 * missing instead. Setting a field to the value it already
 * holds returns the text unchanged, which is what keeps an
 * untouched save byte-identical through the dirty guard.
 */

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>One item serial found in a Borderlands 4 YAML payload.</summary>
    public sealed class Oak2SerialSlot
    {
        // Which serial line this is, counting from the top of
        // the payload. The ordinal is the splice address: it
        // stays valid while other lines keep their shape.
        public int Ordinal { get; set; }

        // "Backpack", "Equipped", "Bank", "Lost Loot" or the
        // nearest container key for anything else.
        public string Container { get; set; }

        // "slot_0" style slot key, or empty for list items.
        public string Slot { get; set; }

        public string Serial { get; set; }
    }

    /// <summary>
    /// Line-level reads and splices over Borderlands 4 YAML.
    /// Paths are key chains ("state", "currencies", "cash");
    /// list entries are addressed by their type value
    /// (state.experience entries carry type: Character /
    /// Specialization, profile vault cards likewise).
    /// </summary>
    public static class Oak2Yaml
    {
        private static readonly Regex _KeyLine = new Regex(
            @"^(?<indent>[ ]*)(?<dash>- )?(?<key>[A-Za-z_][A-Za-z0-9_]*):(?<rest>.*)$",
            RegexOptions.CultureInvariant);

        private static string[] SplitLines(string yaml)
        {
            return (yaml ?? string.Empty).Split('\n');
        }

        private static string JoinLines(string[] lines)
        {
            return string.Join("\n", lines);
        }

        // The value token of a "key: value" line, unquoted,
        // with trailing spaces and a trailing CR removed.
        private static string ValueOf(string rest)
        {
            var value = (rest ?? string.Empty).Trim();
            if (value.Length >= 2 &&
                ((value[0] == '\'' && value[value.Length - 1] == '\'') ||
                 (value[0] == '"' && value[value.Length - 1] == '"')))
            {
                value = value.Substring(1, value.Length - 2);
            }
            return value;
        }

        private sealed class KeyAt
        {
            public int Line;
            public int Indent;
            public bool Dash;
            public string Key;
            public string Rest;
        }

        private static KeyAt ParseKey(string[] lines, int index)
        {
            var line = lines[index].TrimEnd('\r');
            var match = _KeyLine.Match(line);
            if (match.Success == false)
            {
                return null;
            }
            return new KeyAt
            {
                Line = index,
                Indent = match.Groups["indent"].Value.Length,
                Dash = match.Groups["dash"].Success,
                Key = match.Groups["key"].Value,
                Rest = match.Groups["rest"].Value,
            };
        }

        // Finds the line of the last key in the path. Each
        // step searches inside the previous key's block: lines
        // indented deeper than the parent, plus list items
        // ("- type: ...") sitting at the parent's own indent,
        // which is how the game writes experience lists.
        private static int FindPathLine(string[] lines, string[] path)
        {
            int blockStart = 0;
            int blockEnd = lines.Length;
            int parentIndent = -1;
            int found = -1;

            for (int step = 0; step < path.Length; step++)
            {
                found = -1;
                int foundIndent = -1;
                for (int i = blockStart; i < blockEnd; i++)
                {
                    var key = ParseKey(lines, i);
                    if (key == null)
                    {
                        continue;
                    }
                    bool inBlock = step == 0
                        ? key.Dash == false && key.Indent == 0
                        : key.Indent > parentIndent ||
                          (key.Dash == true && key.Indent == parentIndent);
                    if (inBlock == false)
                    {
                        continue;
                    }
                    // The first key at the shallowest indent
                    // inside the block wins: deeper same-named
                    // keys belong to nested blocks.
                    if (key.Key == path[step] &&
                        (found < 0 || key.Indent < foundIndent))
                    {
                        found = i;
                        foundIndent = key.Indent;
                        if (step == 0 || key.Indent == parentIndent + 2)
                        {
                            break;
                        }
                    }
                }
                if (found < 0)
                {
                    return -1;
                }
                if (step == path.Length - 1)
                {
                    return found;
                }

                // The block runs until a line dedents to the
                // parent's level or above (list items at the
                // parent indent belong to the block).
                parentIndent = foundIndent;
                blockStart = found + 1;
                blockEnd = lines.Length;
                for (int i = blockStart; i < lines.Length; i++)
                {
                    var key = ParseKey(lines, i);
                    if (key == null)
                    {
                        continue;
                    }
                    if (key.Indent < parentIndent ||
                        (key.Indent == parentIndent && key.Dash == false))
                    {
                        blockEnd = i;
                        break;
                    }
                }
            }
            return found;
        }

        /// <summary>The scalar at a key path, or null when absent.</summary>
        public static string GetScalar(string yaml, params string[] path)
        {
            var lines = SplitLines(yaml);
            int line = FindPathLine(lines, path);
            if (line < 0)
            {
                return null;
            }
            var key = ParseKey(lines, line);
            var value = ValueOf(key.Rest);
            return value.Length == 0 ? null : value;
        }

        public static bool HasPath(string yaml, params string[] path)
        {
            return FindPathLine(SplitLines(yaml), path) >= 0;
        }

        /// <summary>
        /// Splices a new value onto the line at a key path,
        /// keeping the line's indent, dash, key, spacing,
        /// quoting style and line ending. Absent paths and
        /// unchanged values return the YAML untouched.
        /// </summary>
        public static string SetScalar(string yaml, string value, params string[] path)
        {
            var lines = SplitLines(yaml);
            int line = FindPathLine(lines, path);
            if (line < 0)
            {
                return yaml;
            }
            lines[line] = SpliceValue(lines[line], value);
            return JoinLines(lines);
        }

        private static string SpliceValue(string line, string value)
        {
            bool crlf = line.EndsWith("\r", StringComparison.Ordinal);
            var body = crlf == true ? line.Substring(0, line.Length - 1) : line;
            int colon = body.IndexOf(':');
            if (colon < 0)
            {
                return line;
            }
            var head = body.Substring(0, colon + 1);
            var rest = body.Substring(colon + 1);

            // Keep the original spacing before the value, its
            // quote style and any trailing spaces.
            int lead = 0;
            while (lead < rest.Length && rest[lead] == ' ')
            {
                lead++;
            }
            int trail = rest.Length;
            while (trail > lead && rest[trail - 1] == ' ')
            {
                trail--;
            }
            var oldToken = rest.Substring(lead, trail - lead);
            if (ValueOf(oldToken) == value)
            {
                return line;
            }
            string token = value ?? string.Empty;
            if (oldToken.Length >= 2 &&
                ((oldToken[0] == '\'' && oldToken[oldToken.Length - 1] == '\'') ||
                 (oldToken[0] == '"' && oldToken[oldToken.Length - 1] == '"')))
            {
                char quote = oldToken[0];
                token = quote + token.Replace(
                    quote.ToString(), quote.ToString() + quote.ToString()) + quote;
            }
            else if (NeedsQuoting(token) == true)
            {
                token = "'" + token.Replace("'", "''") + "'";
            }
            if (lead == 0 && token.Length > 0)
            {
                lead = 1;
            }
            return head + new string(' ', lead) + token +
                   new string(' ', rest.Length - trail) +
                   (crlf == true ? "\r" : string.Empty);
        }

        private static bool NeedsQuoting(string value)
        {
            if (value.Length == 0)
            {
                return false;
            }
            foreach (var c in value)
            {
                if (char.IsLetterOrDigit(c) == false &&
                    c != '_' && c != '-' && c != '.' && c != ' ')
                {
                    return true;
                }
            }
            return value.IndexOf(": ", StringComparison.Ordinal) >= 0 ||
                   value.StartsWith(" ", StringComparison.Ordinal) ||
                   value.EndsWith(" ", StringComparison.Ordinal);
        }

        // ---- List entries addressed by type ----

        // The line range of the "- type: <typeValue>" entry
        // inside the list at listPath, or -1. The entry runs
        // until the next dash at the same indent or a dedent.
        private static int FindListEntryLine(
            string[] lines, string typeValue, string[] listPath, out int entryEnd)
        {
            entryEnd = -1;
            int listLine = FindPathLine(lines, listPath);
            if (listLine < 0)
            {
                return -1;
            }
            var listKey = ParseKey(lines, listLine);
            int entryStart = -1;
            int entryIndent = -1;
            for (int i = listLine + 1; i < lines.Length; i++)
            {
                var key = ParseKey(lines, i);
                if (key == null)
                {
                    continue;
                }
                if (key.Indent < listKey.Indent ||
                    (key.Indent == listKey.Indent && key.Dash == false))
                {
                    entryEnd = entryStart >= 0 ? i : -1;
                    return entryStart;
                }
                if (key.Dash == true && key.Key == "type")
                {
                    if (entryStart >= 0)
                    {
                        entryEnd = i;
                        return entryStart;
                    }
                    if (ValueOf(key.Rest) == typeValue)
                    {
                        entryStart = i;
                        entryIndent = key.Indent;
                    }
                }
            }
            entryEnd = entryStart >= 0 ? lines.Length : -1;
            return entryStart;
        }

        /// <summary>
        /// A field of the list entry whose type matches, e.g.
        /// level of the Character experience entry. Null when
        /// the list, entry or field is absent.
        /// </summary>
        public static string GetListEntryScalar(
            string yaml, string typeValue, string field, params string[] listPath)
        {
            var lines = SplitLines(yaml);
            int entryEnd;
            int entryStart = FindListEntryLine(lines, typeValue, listPath, out entryEnd);
            if (entryStart < 0)
            {
                return null;
            }
            for (int i = entryStart; i < entryEnd; i++)
            {
                var key = ParseKey(lines, i);
                if (key != null && key.Key == field)
                {
                    var value = ValueOf(key.Rest);
                    return value.Length == 0 ? null : value;
                }
            }
            return null;
        }

        public static string SetListEntryScalar(
            string yaml, string typeValue, string field, string value,
            params string[] listPath)
        {
            var lines = SplitLines(yaml);
            int entryEnd;
            int entryStart = FindListEntryLine(lines, typeValue, listPath, out entryEnd);
            if (entryStart < 0)
            {
                return yaml;
            }
            for (int i = entryStart; i < entryEnd; i++)
            {
                var key = ParseKey(lines, i);
                if (key != null && key.Key == field)
                {
                    lines[i] = SpliceValue(lines[i], value);
                    return JoinLines(lines);
                }
            }
            return yaml;
        }

        // ---- Serial slots ----

        /// <summary>
        /// Every item serial in the payload, in file order,
        /// labelled by its container (Backpack / Equipped /
        /// Bank / Lost Loot, else the nearest container key).
        /// </summary>
        public static List<Oak2SerialSlot> EnumerateSerials(string yaml)
        {
            var slots = new List<Oak2SerialSlot>();
            var lines = SplitLines(yaml);
            var stack = new List<KeyAt>();
            int ordinal = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var key = ParseKey(lines, i);
                if (key == null)
                {
                    continue;
                }
                // A dash line's key sits one level deeper than
                // its indent suggests ("- serial:" under a
                // slot key at the same indent).
                int effective = key.Indent + (key.Dash == true ? 2 : 0);
                while (stack.Count > 0 &&
                       stack[stack.Count - 1].Indent >= effective)
                {
                    stack.RemoveAt(stack.Count - 1);
                }
                if (key.Key == "serial")
                {
                    var slot = new Oak2SerialSlot
                    {
                        Ordinal = ordinal++,
                        Container = ContainerLabel(stack),
                        Slot = SlotLabel(stack),
                        Serial = ValueOf(key.Rest),
                    };
                    slots.Add(slot);
                    continue;
                }
                stack.Add(new KeyAt
                {
                    Line = i,
                    Indent = effective,
                    Dash = key.Dash,
                    Key = key.Key,
                    Rest = key.Rest,
                });
            }
            return slots;
        }

        private static string ContainerLabel(List<KeyAt> stack)
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                switch (stack[i].Key)
                {
                    case "backpack": return "Backpack";
                    case "equipped": return "Equipped";
                    case "bank": return "Bank";
                    case "lostloot": return "Lost Loot";
                    // Activity records carry a serial-shaped
                    // id that is not an item serial; it is
                    // labelled so panels can leave it alone.
                    case "allactivities": return "Activities";
                }
            }
            return stack.Count > 0 ? Prettify(stack[stack.Count - 1].Key) : "Other";
        }

        private static string SlotLabel(List<KeyAt> stack)
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Key.StartsWith("slot_", StringComparison.Ordinal) == true)
                {
                    return stack[i].Key;
                }
            }
            return string.Empty;
        }

        private static string Prettify(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return "Other";
            }
            return char.ToUpperInvariant(key[0]) +
                   key.Substring(1).Replace('_', ' ');
        }

        /// <summary>
        /// Splices a replacement serial onto the ordinal-th
        /// serial line. An out-of-range ordinal or an
        /// unchanged serial returns the YAML untouched.
        /// </summary>
        public static string SetSerial(string yaml, int ordinal, string serial)
        {
            var lines = SplitLines(yaml);
            int seen = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                var key = ParseKey(lines, i);
                if (key == null || key.Key != "serial")
                {
                    continue;
                }
                seen++;
                if (seen == ordinal)
                {
                    lines[i] = SpliceValue(lines[i], serial);
                    return JoinLines(lines);
                }
            }
            return yaml;
        }

        /// <summary>
        /// Appends one item serial to a slot-map container
        /// ("backpack" in a character save, "bank" in the
        /// profile) as the next free slot_N, cloning the
        /// container's own last slot block so indentation,
        /// quoting and sibling fields match what the game
        /// wrote. The cloned flags/state_flags reset to 1,
        /// the plain seen-item value most stored items carry,
        /// so a pasted item never inherits another item's
        /// favorite/junk marks. Returns null when the
        /// container is absent — a missing container is never
        /// invented.
        /// </summary>
        public static string AddSerialSlot(
            string yaml, string containerKey, string serial)
        {
            var lines = new List<string>(SplitLines(yaml));
            int containerLine = -1;
            int containerIndent = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                var key = ParseKey(lines.ToArray(), i);
                if (key != null && key.Dash == false &&
                    key.Key == containerKey &&
                    ValueOf(key.Rest).Length == 0)
                {
                    containerLine = i;
                    containerIndent = key.Indent;
                    break;
                }
            }

            if (containerLine < 0)
            {
                return null;
            }

            // The container block runs until the first key at
            // or above the container's own indent.
            int blockEnd = lines.Count;
            for (int i = containerLine + 1; i < lines.Count; i++)
            {
                var key = ParseKey(lines.ToArray(), i);
                if (key != null && key.Indent <= containerIndent &&
                    key.Dash == false)
                {
                    blockEnd = i;
                    break;
                }
            }

            int slotIndent = containerIndent + 2;
            int lastSlotLine = -1;
            int lastSlotEnd = -1;
            int maxSlot = -1;
            for (int i = containerLine + 1; i < blockEnd; i++)
            {
                var key = ParseKey(lines.ToArray(), i);
                if (key == null || key.Dash == true ||
                    key.Key.StartsWith("slot_", StringComparison.Ordinal) == false)
                {
                    continue;
                }

                int number;
                if (int.TryParse(key.Key.Substring(5), out number) == false)
                {
                    continue;
                }

                if (lastSlotLine < 0)
                {
                    slotIndent = key.Indent;
                }

                lastSlotLine = i;
                maxSlot = Math.Max(maxSlot, number);
                lastSlotEnd = blockEnd;
                for (int j = i + 1; j < blockEnd; j++)
                {
                    var child = ParseKey(lines.ToArray(), j);
                    if (child != null && child.Dash == false &&
                        child.Indent <= slotIndent)
                    {
                        lastSlotEnd = j;
                        break;
                    }
                }
            }

            var block = new List<string>();
            string pad = new string(' ', slotIndent);
            string childPad = new string(' ', slotIndent + 2);
            if (lastSlotLine >= 0)
            {
                for (int i = lastSlotLine; i < lastSlotEnd; i++)
                {
                    block.Add(lines[i]);
                }

                block[0] = pad + "slot_" + (maxSlot + 1) + ": ";
                bool serialWritten = false;
                for (int i = 1; i < block.Count; i++)
                {
                    var key = ParseKey(block.ToArray(), i);
                    if (key == null)
                    {
                        continue;
                    }

                    if (key.Key == "serial")
                    {
                        block[i] = SpliceValue(block[i], serial);
                        serialWritten = true;
                    }
                    else if (key.Key == "flags" || key.Key == "state_flags")
                    {
                        block[i] = SpliceValue(block[i], "1");
                    }
                }

                if (serialWritten == false)
                {
                    block.Insert(1, childPad + "serial: '" + serial + "'");
                }
            }
            else
            {
                block.Add(pad + "slot_0: ");
                block.Add(childPad + "serial: '" + serial + "'");
                block.Add(childPad + "state_flags: 1");
            }

            int insertAt = lastSlotLine >= 0 ? lastSlotEnd : blockEnd;
            lines.InsertRange(insertAt, block);
            return JoinLines(lines.ToArray());
        }

        /// <summary>How many lines carry a given key (mission counts and the like).</summary>
        public static int CountKey(string yaml, string keyName)
        {
            var lines = SplitLines(yaml);
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var key = ParseKey(lines, i);
                if (key != null && key.Key == keyName)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Top-level block names, in file order.</summary>
        public static List<string> TopLevelKeys(string yaml)
        {
            var keys = new List<string>();
            var lines = SplitLines(yaml);
            for (int i = 0; i < lines.Length; i++)
            {
                var key = ParseKey(lines, i);
                if (key != null && key.Indent == 0 && key.Dash == false)
                {
                    keys.Add(key.Key);
                }
            }
            return keys;
        }
    }
}
