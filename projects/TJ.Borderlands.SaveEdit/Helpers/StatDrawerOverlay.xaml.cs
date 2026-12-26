using System.Windows;
using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    // Right slide-out stat drawer for Inventory/item-customization
    // surfaces (TJ, 2026-12-26). Backpack/Bank swap views do not
    // host this control: swapping gear stays uncluttered, stats
    // live where items are customized.
    public partial class StatDrawerOverlay : UserControl
    {
        public static readonly DependencyProperty DrawerContentProperty =
            DependencyProperty.Register(
                nameof(DrawerContent),
                typeof(object),
                typeof(StatDrawerOverlay),
                new PropertyMetadata(null));

        public object DrawerContent
        {
            get { return this.GetValue(DrawerContentProperty); }
            set { this.SetValue(DrawerContentProperty, value); }
        }

        public StatDrawerOverlay()
        {
            this.InitializeComponent();
            // If the drawer was left open last session, start open
            // with no slide-in animation on first load.
            if (SettingsViewModel.CurrentStatDrawerOpen == true &&
                this.RenderTransform is System.Windows.Media.TranslateTransform transform)
            {
                transform.X = 0;
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            SettingsViewModel.SetStatDrawerOpen(false);
        }
    }
}
