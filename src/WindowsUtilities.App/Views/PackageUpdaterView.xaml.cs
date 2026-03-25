using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WindowsUtilities.App.Views;

public partial class PackageUpdaterView : UserControl
{
    private GridViewColumnHeader? _lastHeaderClicked = null;
    private ListSortDirection _lastDirection = ListSortDirection.Ascending;

    public PackageUpdaterView()
    {
        InitializeComponent();
    }

    private void GridViewColumnHeaderClickedHandler(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader headerClicked || headerClicked.Role == GridViewColumnHeaderRole.Padding)
            return;

        string? sortBy = null;
        var column = headerClicked.Column;
        if (column == null) return;

        if (column.DisplayMemberBinding is Binding binding)
        {
            sortBy = binding.Path.Path;
        }
        else
        {
            var gridView = (GridView)PackagesList.View;
            int index = gridView.Columns.IndexOf(column);
            if (index == 4) sortBy = "AvailableVersion";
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
        if (PackagesList.ItemsSource is ICollectionView dataView)
        {
            dataView.SortDescriptions.Clear();
            dataView.SortDescriptions.Add(new SortDescription(sortBy, direction));
            dataView.Refresh();
        }
    }
}
