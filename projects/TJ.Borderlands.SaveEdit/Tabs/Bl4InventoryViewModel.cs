// Borderlands 4 Inventory panel: backpack, equipped and
// Lost Loot items. Selecting an item opens the part editor
// (Bl4ItemEditorViewModel) with its level and numbered
// part slots; the serial grid stays for direct serial
// edits. Same Inventory section slot as every other game.
// Every change must round-trip through the serial codec
// exactly before anything writes, and part names are never
// guessed at without game data.

using System;
using System.Collections.ObjectModel;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4InventoryViewModel))]
    internal class Bl4InventoryViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = string.Empty;
        private Bl4SerialRow _SelectedRow;

        public Bl4ItemEditorViewModel ItemEditor { get; } =
            new Bl4ItemEditorViewModel();

        public Bl4SerialRow SelectedRow
        {
            get { return this._SelectedRow; }
            set
            {
                if (this._SelectedRow != value)
                {
                    this._SelectedRow = value;
                    this.NotifyOfPropertyChange(nameof(SelectedRow));
                    this.NotifyOfPropertyChange(nameof(CanCopyCode));
                    this.ItemEditor.SetRow(value);
                }
            }
        }
        private int _ActiveSlot;
        private long _ImportedActiveSlot;

        public ObservableCollection<Bl4SerialRow> SerialRows { get; } =
            new ObservableCollection<Bl4SerialRow>();

        public string SummaryText
        {
            get { return this._SummaryText; }
            private set
            {
                if (this._SummaryText != value)
                {
                    this._SummaryText = value;
                    this.NotifyOfPropertyChange(nameof(SummaryText));
                }
            }
        }

        public int ActiveSlot
        {
            get { return this._ActiveSlot; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._ActiveSlot != clamped)
                {
                    this._ActiveSlot = clamped;
                    this.NotifyOfPropertyChange(nameof(ActiveSlot));
                }
            }
        }

        public void ImportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            // Item serials only: activity records carry a
            // serial-shaped id that is not an item and must
            // never be edited as one.
            Bl4SaveFields.FillSerialRows(
                this.SerialRows, yaml, slot => slot.Container != "Activities");
            this._ImportedActiveSlot = Bl4SaveFields.GetLong(
                yaml, 0, "state", "inventory", "active_slot");
            this._ActiveSlot = Bl4SaveFields.ClampToBox(this._ImportedActiveSlot);
            this.NotifyOfPropertyChange(nameof(ActiveSlot));
            this.NotifyOfPropertyChange(nameof(CanPasteCode));
            this.SummaryText =
                Bl4SaveFields.CountSerials(yaml, "Backpack") + " Backpack Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Equipped") + " Equipped Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Lost Loot") + " Lost Loot Item(s). " +
                "Select an item to edit its level and parts below, or edit a " +
                "serial directly; either way I prove the change round-trips " +
                "through the codec before saving. The bank lives in profile.sav, " +
                "on the Profile section, with the same part editor.";
        }

        // Copy Code / Paste Code (2026-12-24): the selected
        // item's serial as a BL4(...) code anyone can paste
        // into their backpack, and pasting codes (or bare
        // serials) back in as new backpack slots. Every
        // pasted serial is codec-validated before a row is
        // added, so a bad code changes nothing.
        public bool CanCopyCode
        {
            get { return this._SelectedRow != null; }
        }

        public bool CanPasteCode
        {
            get { return this.SerialRows.Count > 0; }
        }

        public void CopyCode()
        {
            if (this.CanCopyCode == false)
            {
                return;
            }

            BackpackViewModel.CopyTextToClipboard(
                SerialShareCodes.MakeBl4Code(this._SelectedRow.Serial));
        }

        public void PasteCode()
        {
            if (this.CanPasteCode == false)
            {
                return;
            }

            string text;
            if (TjClipboard.GetText(out text) != TjClipboard.Result.Success)
            {
                this.SummaryText = "Clipboard failure — nothing was pasted.";
                return;
            }

            string[] serials;
            string error;
            if (SerialShareCodes.TryParseBl4Codes(
                    text, out serials, out error) == false)
            {
                this.SummaryText = error + " Nothing was added.";
                return;
            }

            Bl4SerialRow last = null;
            foreach (var serial in serials)
            {
                last = new Bl4SerialRow
                {
                    Ordinal = -1,
                    Container = "Backpack",
                    Slot = "Pasted",
                    OriginalSerial = null,
                    Serial = serial,
                    IsNew = true,
                };
                this.SerialRows.Add(last);
            }

            this.SelectedRow = last;
            this.SummaryText =
                serials.Length + " pasted item(s) added to the backpack. " +
                "They land in the save when you save, with the original " +
                "backed up automatically first.";
        }

        public void ExportData(Oak2SaveFile save)
        {
            var yaml = Bl4SaveFields.ExportSerialRows(
                save.YamlText, this.SerialRows, "backpack");
            yaml = Bl4SaveFields.SetLongIfChanged(
                yaml, this._ActiveSlot, this._ImportedActiveSlot,
                "state", "inventory", "active_slot");
            save.YamlText = yaml;
        }

        public void ClearData()
        {
            this.SelectedRow = null;
            this.ItemEditor.Clear();
            this.SerialRows.Clear();
            this.SummaryText = string.Empty;
            this._ActiveSlot = 0;
            this.NotifyOfPropertyChange(nameof(ActiveSlot));
            this.NotifyOfPropertyChange(nameof(CanPasteCode));
        }
    }
}
