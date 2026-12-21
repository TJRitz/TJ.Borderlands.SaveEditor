using System.Windows;
using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4ItemEditorView : UserControl
    {
        public Bl4ItemEditorView()
        {
            this.InitializeComponent();
        }

        private void OnAddPartClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as Bl4ItemEditorViewModel;
            if (viewModel != null)
            {
                viewModel.AddPart();
            }
        }

        private void OnDuplicatePartClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as Bl4ItemEditorViewModel;
            var button = sender as Button;
            if (viewModel != null && button != null)
            {
                viewModel.DuplicatePart(button.Tag as Bl4PartRow);
            }
        }

        private void OnRemovePartClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as Bl4ItemEditorViewModel;
            var button = sender as Button;
            if (viewModel != null && button != null)
            {
                viewModel.RemovePart(button.Tag as Bl4PartRow);
            }
        }
    }
}
