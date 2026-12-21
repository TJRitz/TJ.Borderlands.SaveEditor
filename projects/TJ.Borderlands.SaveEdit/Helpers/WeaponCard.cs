// Standardized weapon-card sidebar (2026-12-21).
// One card for every game: icon, label, value and a plain
// English detail line saying what the part adds, shown
// before the game ever loads. Exact computed numbers come
// from each game's own extracted formulas where the editor
// has them; where game data has not been extracted yet the
// card says so plainly instead of inventing a number.
using System;
using System.Collections.ObjectModel;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class WeaponCardLine
    {
        public string Icon { get; set; }
        public string Label { get; set; }
        public string Value { get; set; }
        public string Detail { get; set; }
    }

    internal sealed class WeaponCardModel : TjPropertyChangedBase
    {
        private string _Title = "Weapon Card";
        private string _Subtitle = string.Empty;
        private string _Note = string.Empty;

        public string GameKey { get; set; }

        public string Title
        {
            get { return this._Title; }
            set { this._Title = value; this.NotifyOfPropertyChange(nameof(Title)); }
        }

        public string Subtitle
        {
            get { return this._Subtitle; }
            set { this._Subtitle = value; this.NotifyOfPropertyChange(nameof(Subtitle)); }
        }

        public string Note
        {
            get { return this._Note; }
            set { this._Note = value; this.NotifyOfPropertyChange(nameof(Note)); }
        }

        public ObservableCollection<WeaponCardLine> Lines { get; } =
            new ObservableCollection<WeaponCardLine>();

        public void Clear(string title, string subtitle, string note)
        {
            this.Title = title;
            this.Subtitle = subtitle;
            this.Note = note;
            this.Lines.Clear();
        }

        public void Add(string label, string value, string detail)
        {
            this.Lines.Add(new WeaponCardLine
            {
                Icon = SettingsViewModel.CurrentWeaponCardIcons == true
                    ? WeaponCardIcons.ForLabel(label)
                    : string.Empty,
                Label = label,
                Value = value,
                Detail = detail,
            });
        }
    }

    internal static class WeaponCardIcons
    {
        // Text glyphs, not emoji: they render in every theme
        // font and read as card icons next to the label.
        public static string ForLabel(string label)
        {
            string text = (label ?? string.Empty).ToLowerInvariant();
            if (text.Contains("damage") == true) return "◆";
            if (text.Contains("accuracy") == true) return "◎";
            if (text.Contains("handling") == true) return "✥";
            if (text.Contains("reload") == true) return "↻";
            if (text.Contains("fire rate") == true ||
                text.Contains("attack speed") == true) return "»";
            if (text.Contains("magazine") == true) return "▦";
            if (text.Contains("zoom") == true ||
                text.Contains("scope") == true) return "⌖";
            if (text.Contains("critical") == true) return "✦";
            if (text.Contains("element") == true ||
                text.Contains("status") == true) return "☣";
            if (text.Contains("shield") == true ||
                text.Contains("capacity") == true) return "⛨";
            if (text.Contains("health") == true) return "✚";
            if (text.Contains("level") == true) return "▲";
            if (text.Contains("score") == true) return "★";
            if (text.Contains("part") == true) return "⚙";
            if (text.Contains("anointment") == true ||
                text.Contains("enchantment") == true) return "✧";
            return "•";
        }
    }

    internal static class WeaponCardPalette
    {
        // Original-game card colours, one box per game. Used
        // only when Settings picks Original Game; Follow
        // Theme uses the theme brushes and Modern uses the
        // neutral modern palette below.
        public static void ForGame(
            string gameKey, out string background,
            out string accent, out string text)
        {
            switch ((gameKey ?? string.Empty).ToLowerInvariant())
            {
                case "bl1":
                    background = "#2A2118"; accent = "#C8A24A"; text = "#F3E9D2"; break;
                case "bl2":
                    background = "#241A12"; accent = "#E87722"; text = "#FFF3E6"; break;
                case "tps":
                    background = "#10222A"; accent = "#3EC6E0"; text = "#E6F7FC"; break;
                case "bl3":
                    background = "#221F10"; accent = "#F2C230"; text = "#FFF8DE"; break;
                case "wl":
                    background = "#211430"; accent = "#B678E8"; text = "#F4EAFE"; break;
                case "bl4":
                    background = "#0F2422"; accent = "#2ED3B7"; text = "#E2FFF8"; break;
                default:
                    background = "#1E1E24"; accent = "#E87722"; text = "#FFFFFF"; break;
            }
        }

        public static void Modern(
            out string background, out string accent, out string text)
        {
            background = "#17181D"; accent = "#6EA8FE"; text = "#F2F4F8";
        }
    }
}
