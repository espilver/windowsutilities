using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WindowsUtilities.App.Views;

public partial class DeepUninstallerView : UserControl
{
    private GridViewColumnHeader? _lastHeaderClicked = null;
    private ListSortDirection _lastDirection = ListSortDirection.Ascending;

    public DeepUninstallerView()
    {
        InitializeComponent();
    }

    private void GridViewColumnHeaderClickedHandler(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader headerClicked || headerClicked.Role == GridViewColumnHeaderRole.Padding)
            return;

        string? sortBy = null;

        // Determine sort property by column index or DisplayMemberBinding
        var column = headerClicked.Column;
        if (column == null) return;

        if (column.DisplayMemberBinding is Binding binding)
        {
            sortBy = binding.Path.Path;
            if (sortBy == "Size") sortBy = "SizeBytes"; // Sort by raw bytes instead of formatted string
        }
        else
        {
            // Fallback for templated columns (Index 1 is Name)
            var gridView = (GridView)ProgramsList.View;
            int index = gridView.Columns.IndexOf(column);
            if (index == 1) sortBy = "Name";
            // Index 0 is CheckBox, ignore
        }

        if (string.IsNullOrEmpty(sortBy)) return;

        var direction = ListSortDirection.Ascending;
        if (headerClicked == _lastHeaderClicked && _lastDirection == ListSortDirection.Ascending)
        {
            direction = ListSortDirection.Descending;
        }

        Sort(sortBy, direction);

        _lastHeaderClicked = headerClicked;
        _lastDirection = direction;
    }

    private void Sort(string sortBy, ListSortDirection direction)
    {
        if (ProgramsList.ItemsSource is ICollectionView dataView)
        {
            dataView.SortDescriptions.Clear();
            var sd = new SortDescription(sortBy, direction);
            dataView.SortDescriptions.Add(sd);
            dataView.Refresh();
        }
    }
}
