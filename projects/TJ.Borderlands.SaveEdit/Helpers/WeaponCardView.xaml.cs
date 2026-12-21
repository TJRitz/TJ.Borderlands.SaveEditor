using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TJ.Borderlands.SaveEdit
{
    public partial class WeaponCardView : UserControl
    {
        public WeaponCardView()
        {
            this.InitializeComponent();
            this.DataContextChanged += delegate { this.ApplyStyle(); };
            this.Loaded += delegate { this.ApplyStyle(); };
        }

        // Follow Theme: theme brushes. Original Game: the
        // per-game box colours. Modern: neutral modern card.
        // Compact shrinks padding and type from Settings.
        private void ApplyStyle()
        {
            var model = this.DataContext as WeaponCardModel;
            string style = SettingsViewModel.CurrentWeaponCardStyle;
            bool compact = SettingsViewModel.CurrentWeaponCardCompact;
            this.CardBorder.Padding = new Thickness(compact == true ? 9 : 14);
            this.TitleText.FontSize = compact == true ? 15 : 17;

            if (string.Equals(style, "Original Game", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(style, "Modern", StringComparison.OrdinalIgnoreCase) == true)
            {
                string background, accent, text;
                if (string.Equals(style, "Modern", StringComparison.OrdinalIgnoreCase) == true)
                {
                    WeaponCardPalette.Modern(out background, out accent, out text);
                }
                else
                {
                    WeaponCardPalette.ForGame(
                        model == null ? null : model.GameKey,
                        out background, out accent, out text);
                }

                this.CardBorder.Background = Brush(background);
                this.CardBorder.BorderBrush = Brush(accent);
                this.Foreground = Brush(text);
                this.TitleText.Foreground = Brush(accent);
            }
            else
            {
                this.CardBorder.SetResourceReference(
                    Border.BackgroundProperty, "TjSurface");
                this.CardBorder.SetResourceReference(
                    Border.BorderBrushProperty, "TjAccent");
                this.ClearValue(ForegroundProperty);
                this.TitleText.SetResourceReference(
                    TextBlock.ForegroundProperty, "TjAccent");
            }
        }

        private static SolidColorBrush Brush(string hex)
        {
            return new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(hex));
        }
    }
}
