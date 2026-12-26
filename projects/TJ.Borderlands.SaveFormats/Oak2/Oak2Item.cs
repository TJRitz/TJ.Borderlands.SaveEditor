/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 (Oak2) item editing on top of the serial
 * token codec: the decoded structure in plain terms, with
 * level and part edits gated by a decode -> encode ->
 * decode round-trip before anything is written.
 *
 * What the donated-save corpus proves (2,762 item serials,
 * analysed in aggregate): 2,761 carry the same header
 * shape — an item type id, two fixed values, then a value
 * that runs 30-70 in step with character level, which is
 * the item level — followed by part tokens. Part tokens
 * carry a numeric part id and optionally a value or a list
 * of values; 471 distinct part ids appear. What the corpus
 * Part and item-type names come from Oak2PartNames,
 * validated against this corpus: every part on every
 * unique donated item resolves to a real name, nested
 * category references included. Rarity and named
 * legendary display names come from the first part,
 * the rarity component, validated on 99.5% of unique
 * donated items; anything unproven stays blank. Text tokens stored in the serial (cosmetic
 * names) are shown exactly as stored.
 */

using System;
using System.Collections.Generic;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>One part slot of a decoded Borderlands 4 item.</summary>
    public sealed class Oak2ItemPart
    {
        // Index into the token stream, so an edit lands on
        // exactly this token and nothing else moves.
        public int TokenIndex { get; set; }
        public long PartId { get; set; }
        public Oak2SerialPartKind Kind { get; set; }
        public long Value { get; set; }
        public List<Oak2SerialPartValue> Values { get; set; }
        // Plain part name from Oak2PartNames, or null when
        // the tables cannot name this part honestly.
        public string Name { get; set; }

        public string KindText
        {
            get
            {
                switch (this.Kind)
                {
                    case Oak2SerialPartKind.Integer: return "Part With A Value";
                    case Oak2SerialPartKind.List: return "Part With A Value List";
                    default: return "Plain Part";
                }
            }
        }
    }

    /// <summary>
    /// A decoded Borderlands 4 item: header facts the corpus
    /// proves, its part slots, and gated edits. Every edit
    /// re-encodes and re-decodes and only succeeds when the
    /// new serial round-trips with exactly the intended
    /// tokens; a refused edit changes nothing.
    /// </summary>
    public sealed class Oak2Item
    {
        // The serial varint field is 16 bits wide; values
        // past that cannot be stored and are refused.
        public const long MaxStoredValue = 65535;
        // Corpus levels run 30-70. The editor allows 1-100
        // and refuses outside it plainly instead of clamping
        // behind the player's back.
        public const long MinLevel = 1;
        public const long MaxLevel = 100;

        private readonly List<Oak2SerialToken> _Tokens;

        private Oak2Item(List<Oak2SerialToken> tokens)
        {
            this._Tokens = tokens;
            this.Parts = new List<Oak2ItemPart>();
            this.Texts = new List<string>();
            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.Kind == Oak2SerialTokenKind.Part)
                {
                    this.Parts.Add(new Oak2ItemPart
                    {
                        TokenIndex = i,
                        PartId = token.PartIndex,
                        Kind = token.PartKind,
                        Value = token.PartValue,
                        Values = token.PartValues,
                    });
                }
                else if (token.Kind == Oak2SerialTokenKind.Text &&
                         string.IsNullOrEmpty(token.Text) == false)
                {
                    this.Texts.Add(token.Text);
                }
            }
            // Header shape proven on 2,761 of 2,762 donated
            // serials: type id, separator, 0, separator, 1,
            // separator, level, separator.
            this.HasHeader = tokens.Count > 7 &&
                (tokens[0].Kind == Oak2SerialTokenKind.VarBit ||
                 tokens[0].Kind == Oak2SerialTokenKind.VarInt) &&
                tokens[1].Kind == Oak2SerialTokenKind.Separator2 &&
                tokens[2].Kind == Oak2SerialTokenKind.VarInt && tokens[2].Value == 0 &&
                tokens[3].Kind == Oak2SerialTokenKind.Separator2 &&
                tokens[4].Kind == Oak2SerialTokenKind.VarInt &&
                tokens[5].Kind == Oak2SerialTokenKind.Separator2 &&
                tokens[6].Kind == Oak2SerialTokenKind.VarInt &&
                tokens[7].Kind == Oak2SerialTokenKind.Separator1;
            if (this.HasHeader == true)
            {
                this.TypeId = tokens[0].Value;
                this.Level = tokens[6].Value;
                foreach (var part in this.Parts)
                {
                    part.Name = Oak2PartNames.PartName(this.TypeId, part);
                }
            }
        }

        public bool HasHeader { get; private set; }
        public long TypeId { get; private set; }
        // Plain item type name (Jakobs Pistol, Tediore
        // Enhancement, ...), or null when unknown.
        public string TypeName
        {
            get
            {
                return this.HasHeader == true
                    ? Oak2PartNames.TypeName(this.TypeId)
                    : null;
            }
        }
        public long Level { get; private set; }
        // Rarity (Common .. Legendary, Pearl) from the
        // first part, or null when unproven.
        public string Rarity
        {
            get
            {
                return this.HasHeader == true && this.Parts.Count > 0
                    ? Oak2PartNames.RarityName(this.TypeId, this.Parts[0].PartId)
                    : null;
            }
        }
        // Named legendary or pearlescent display name
        // (Zipper, Bonnie and Clyde), or null.
        public string DisplayName
        {
            get
            {
                return this.HasHeader == true && this.Parts.Count > 0
                    ? Oak2PartNames.DisplayName(this.TypeId, this.Parts[0].PartId)
                    : null;
            }
        }
        // Generated prefix/base name proven by the parts
        // (shield augment words, enhancement stat prefix
        // and core name), a gun's licensed-part prefix
        // word, or null.
        public string GeneratedName
        {
            get
            {
                return this.HasHeader == true
                    ? Oak2PartNames.GeneratedName(
                          this.TypeId, this.Parts)
                    : null;
            }
        }
        // Full generated weapon name: licensed-part prefix
        // + stat prefix + barrel title, or the named
        // legendary/pearl name alone. Null when the data
        // cannot prove a name; never guessed.
        public string FullName
        {
            get
            {
                return this.HasHeader == true
                    ? Oak2WeaponStats.FullName(
                          this.TypeId, this.Parts)
                    : null;
            }
        }
        // Computed card stat lines for a weapon (fire
        // rate, magazine, and every stat its parts move),
        // empty for non-weapons.
        public System.Collections.Generic.List<Oak2CardStat> CardStats
        {
            get
            {
                return this.HasHeader == true
                    ? Oak2WeaponStats.CardStats(
                          this.TypeId, this.Parts, this.Rarity)
                    : new System.Collections.Generic.List<Oak2CardStat>();
            }
        }
        public List<Oak2ItemPart> Parts { get; private set; }
        public List<string> Texts { get; private set; }

        public static bool TryParse(string serial, out Oak2Item item, out string error)
        {
            item = null;
            if (Oak2Serial.TryValidate(serial, out error) == false)
            {
                return false;
            }
            try
            {
                item = new Oak2Item(Oak2Serial.Decode(serial));
                error = null;
                return true;
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Plain one-line summary: display name and rarity
        /// when the rarity component proves them, type and
        /// level, part count, stored text.
        /// </summary>
        public string SummaryText
        {
            get
            {
                var text = this.HasHeader == true
                    ? ((this.FullName ?? this.DisplayName ??
                        this.GeneratedName) != null
                          ? (this.FullName ?? this.DisplayName ??
                             this.GeneratedName) + " · "
                          : "") +
                      (this.Rarity != null ? this.Rarity + " " : "") +
                      (this.TypeName ?? "Item Type " + this.TypeId) +
                      " · Level " + this.Level
                    : "Item (header shape not recognised)";
                text += " · " + this.Parts.Count +
                        (this.Parts.Count == 1 ? " Part" : " Parts");
                if (this.Texts.Count > 0)
                {
                    text += " · \"" + string.Join("\", \"", this.Texts.ToArray()) + "\"";
                }
                return text;
            }
        }

        private static Oak2SerialToken Clone(Oak2SerialToken token)
        {
            var copy = new Oak2SerialToken
            {
                Kind = token.Kind,
                Value = token.Value,
                PartKind = token.PartKind,
                PartIndex = token.PartIndex,
                PartValue = token.PartValue,
                Text = token.Text,
            };
            if (token.PartValues != null)
            {
                copy.PartValues = new List<Oak2SerialPartValue>();
                foreach (var value in token.PartValues)
                {
                    copy.PartValues.Add(new Oak2SerialPartValue
                    {
                        IsVarBit = value.IsVarBit,
                        Value = value.Value,
                    });
                }
            }
            return copy;
        }

        private List<Oak2SerialToken> CloneTokens()
        {
            var copy = new List<Oak2SerialToken>();
            foreach (var token in this._Tokens)
            {
                copy.Add(Clone(token));
            }
            return copy;
        }

        // Trailing separator tokens are bit padding: adding
        // or removing a part shifts the stream length and
        // the padding count changes with it, while the
        // encoded serial stays stable under re-encode
        // (proven on all 2,761 part-carrying donated
        // serials). The gate therefore compares the token
        // streams past that trailing padding.
        private static int TrimmedCount(List<Oak2SerialToken> tokens)
        {
            int count = tokens.Count;
            while (count > 0 &&
                   tokens[count - 1].Kind == Oak2SerialTokenKind.Separator1)
            {
                count--;
            }
            return count;
        }

        private static bool TokensEqual(
            List<Oak2SerialToken> a, List<Oak2SerialToken> b)
        {
            if (TrimmedCount(a) != TrimmedCount(b))
            {
                return false;
            }
            for (int i = 0; i < TrimmedCount(a); i++)
            {
                var x = a[i];
                var y = b[i];
                if (x.Kind != y.Kind || x.Value != y.Value ||
                    x.PartKind != y.PartKind || x.PartIndex != y.PartIndex ||
                    x.PartValue != y.PartValue || x.Text != y.Text)
                {
                    return false;
                }
                int xCount = x.PartValues == null ? 0 : x.PartValues.Count;
                int yCount = y.PartValues == null ? 0 : y.PartValues.Count;
                if (xCount != yCount)
                {
                    return false;
                }
                for (int j = 0; j < xCount; j++)
                {
                    if (x.PartValues[j].IsVarBit != y.PartValues[j].IsVarBit ||
                        x.PartValues[j].Value != y.PartValues[j].Value)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        // The gate every edit passes: encode the edited
        // tokens, decode the result, and require exactly the
        // intended tokens back. Anything else is refused and
        // the original serial stands.
        private static bool TryGate(
            List<Oak2SerialToken> edited, out string serial, out string error)
        {
            serial = null;
            error = null;
            string encoded;
            List<Oak2SerialToken> decoded;
            try
            {
                encoded = Oak2Serial.Encode(edited);
                decoded = Oak2Serial.Decode(encoded);
            }
            catch (Exception ex)
            {
                error = "That edit does not survive the Borderlands 4 serial codec (" +
                        ex.Message + "), so nothing was changed.";
                return false;
            }
            if (TokensEqual(edited, decoded) == false ||
                Oak2Serial.TryValidate(encoded, out error) == false)
            {
                error = "That edit does not round-trip through the Borderlands 4 " +
                        "serial codec, so nothing was changed and your item is untouched.";
                return false;
            }
            serial = encoded;
            return true;
        }

        private static bool CheckStored(long value, string what, out string error)
        {
            error = null;
            if (value < 0 || value > MaxStoredValue)
            {
                error = what + " must be between 0 and " + MaxStoredValue +
                        " — that is all the serial field can store — so nothing was changed.";
                return false;
            }
            return true;
        }

        public bool TrySetLevel(long level, out string serial, out string error)
        {
            serial = null;
            error = null;
            if (this.HasHeader == false)
            {
                error = "This item's header shape is not one I recognise, so I will " +
                        "not guess which value is its level. Nothing was changed.";
                return false;
            }
            if (level < MinLevel || level > MaxLevel)
            {
                error = "Item level must be between " + MinLevel + " and " + MaxLevel +
                        ". Real items in donated saves run 30-70, so I refuse outside " +
                        MinLevel + "-" + MaxLevel + " instead of clamping behind your back.";
                return false;
            }
            var edited = this.CloneTokens();
            edited[6].Value = level;
            return TryGate(edited, out serial, out error);
        }

        public bool TryReplacePart(
            int partOrdinal, long newPartId, out string serial, out string error)
        {
            serial = null;
            if (CheckStored(newPartId, "A part id", out error) == false)
            {
                return false;
            }
            if (partOrdinal < 0 || partOrdinal >= this.Parts.Count)
            {
                error = "That part slot does not exist on this item, so nothing was changed.";
                return false;
            }
            var edited = this.CloneTokens();
            edited[this.Parts[partOrdinal].TokenIndex].PartIndex = newPartId;
            return TryGate(edited, out serial, out error);
        }

        public bool TrySetPartValue(
            int partOrdinal, long value, out string serial, out string error)
        {
            serial = null;
            if (CheckStored(value, "A part value", out error) == false)
            {
                return false;
            }
            if (partOrdinal < 0 || partOrdinal >= this.Parts.Count ||
                this.Parts[partOrdinal].Kind != Oak2SerialPartKind.Integer)
            {
                error = "Only a part that already carries a value can have that value " +
                        "edited, so nothing was changed.";
                return false;
            }
            var edited = this.CloneTokens();
            edited[this.Parts[partOrdinal].TokenIndex].PartValue = value;
            return TryGate(edited, out serial, out error);
        }

        public bool TrySetPartListValue(
            int partOrdinal, int valueOrdinal, long value,
            out string serial, out string error)
        {
            serial = null;
            if (CheckStored(value, "A part value", out error) == false)
            {
                return false;
            }
            if (partOrdinal < 0 || partOrdinal >= this.Parts.Count ||
                this.Parts[partOrdinal].Kind != Oak2SerialPartKind.List ||
                this.Parts[partOrdinal].Values == null ||
                valueOrdinal < 0 || valueOrdinal >= this.Parts[partOrdinal].Values.Count)
            {
                error = "That value does not exist in this part's list, so nothing was changed.";
                return false;
            }
            var edited = this.CloneTokens();
            edited[this.Parts[partOrdinal].TokenIndex]
                .PartValues[valueOrdinal].Value = value;
            return TryGate(edited, out serial, out error);
        }

        // A new plain part joins the existing part block,
        // right after the last part token (or at the end when
        // the item has none). The gate proves the result
        // decodes back exactly; whether the game accepts the
        // extra part is an in-game question, said plainly in
        // the panel.
        public bool TryAddPart(long partId, out string serial, out string error)
        {
            serial = null;
            if (CheckStored(partId, "A part id", out error) == false)
            {
                return false;
            }
            var edited = this.CloneTokens();
            int insertAt = edited.Count;
            if (this.Parts.Count > 0)
            {
                insertAt = this.Parts[this.Parts.Count - 1].TokenIndex + 1;
            }
            edited.Insert(insertAt, new Oak2SerialToken
            {
                Kind = Oak2SerialTokenKind.Part,
                PartKind = Oak2SerialPartKind.None,
                PartIndex = partId,
            });
            return TryGate(edited, out serial, out error);
        }

        // Hybrid stacking: add the same plain part as many
        // times as asked. The Borderlands 4 serial is a
        // token stream with no part-count field, so the
        // editor sets no limit of its own here; the game
        // decides what it accepts in game. One gate proves
        // the whole stack decodes back exactly.
        public bool TryAddParts(long partId, long count, out string serial, out string error)
        {
            serial = null;
            if (count < 1)
            {
                error = "Stack count must be at least 1, so nothing was changed.";
                return false;
            }
            if (CheckStored(partId, "A part id", out error) == false)
            {
                return false;
            }
            var edited = this.CloneTokens();
            int insertAt = edited.Count;
            if (this.Parts.Count > 0)
            {
                insertAt = this.Parts[this.Parts.Count - 1].TokenIndex + 1;
            }
            for (long i = 0; i < count; i++)
            {
                edited.Insert(insertAt, new Oak2SerialToken
                {
                    Kind = Oak2SerialTokenKind.Part,
                    PartKind = Oak2SerialPartKind.None,
                    PartIndex = partId,
                });
            }
            return TryGate(edited, out serial, out error);
        }

        // Duplicate an existing part (value and value list
        // included) as many times as asked, right after the
        // original. No editor limit; see TryAddParts.
        public bool TryDuplicatePart(int partOrdinal, long count, out string serial, out string error)
        {
            serial = null;
            error = null;
            if (count < 1)
            {
                error = "Stack count must be at least 1, so nothing was changed.";
                return false;
            }
            if (partOrdinal < 0 || partOrdinal >= this.Parts.Count)
            {
                error = "That part slot does not exist on this item, so nothing was changed.";
                return false;
            }
            var edited = this.CloneTokens();
            int tokenIndex = this.Parts[partOrdinal].TokenIndex;
            for (long i = 0; i < count; i++)
            {
                edited.Insert(tokenIndex + 1, Clone(edited[tokenIndex]));
            }
            return TryGate(edited, out serial, out error);
        }

        public bool TryRemovePart(int partOrdinal, out string serial, out string error)
        {
            serial = null;
            error = null;
            if (partOrdinal < 0 || partOrdinal >= this.Parts.Count)
            {
                error = "That part slot does not exist on this item, so nothing was changed.";
                return false;
            }
            var edited = this.CloneTokens();
            edited.RemoveAt(this.Parts[partOrdinal].TokenIndex);
            return TryGate(edited, out serial, out error);
        }
    }
}
