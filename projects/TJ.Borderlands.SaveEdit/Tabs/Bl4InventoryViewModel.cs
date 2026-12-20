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
            this.SummaryText =
                Bl4SaveFields.CountSerials(yaml, "Backpack") + " Backpack Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Equipped") + " Equipped Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Lost Loot") + " Lost Loot Item(s). " +
                "Select an item to edit its level and parts below, or edit a " +
                "serial directly; either way I prove the change round-trips " +
                "through the codec before saving. The bank lives in profile.sav, " +
                "on the Profile section, with the same part editor.";
        }

        public void ExportData(Oak2SaveFile save)
        {
            var yaml = Bl4SaveFields.ExportSerialRows(save.YamlText, this.SerialRows);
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
        }
    }
}
