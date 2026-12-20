using System.Windows;
using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakItemEditorView : UserControl
    {
        public OakItemEditorView()
        {
            this.InitializeComponent();
        }

        private void OnCreateWeaponClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as OakItemEditorViewModel;
            if (viewModel != null)
            {
                viewModel.CreateWeapon();
            }
        }

        private void OnDuplicateClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as OakItemEditorViewModel;
            if (viewModel != null)
            {
                viewModel.DuplicateSelected();
            }
        }

        private void OnAddGenericClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as OakItemEditorViewModel;
            if (viewModel != null)
            {
                viewModel.AddGenericPart();
            }
        }

        private void OnRemoveGenericClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as OakItemEditorViewModel;
            var button = sender as Button;
            if (viewModel != null && button != null)
            {
                viewModel.RemoveGenericPart(button.Tag as OakPartRow);
            }
        }
    }
}
