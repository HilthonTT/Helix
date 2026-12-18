namespace Helix.App.Views.Drives;

public sealed partial class DashboardOverview : ContentView
{
    private const double ThreeColumnWidth = 900;
    private const double TwoColumnWidth = 600;

    private int _columns = 3;

    public DashboardOverview()
    {
        InitializeComponent();

        Cards.SizeChanged += (_, _) => Arrange(Cards.Width);
    }

    public Task RefreshNasAsync() => NasHealth.RefreshAsync();

    private void Arrange(double width)
    {
        if (width <= 0)
        {
            return;
        }

        int columns = width >= ThreeColumnWidth ? 3 : width >= TwoColumnWidth ? 2 : 1;

        if (columns == _columns)
        {
            return;
        }

        _columns = columns;

        int rows = columns switch
        {
            3 => 2,
            2 => 3,
            _ => 5,
        };

        Cards.RowDefinitions = [.. Enumerable.Range(0, rows).Select(_ => new RowDefinition(GridLength.Auto))];
        Cards.ColumnDefinitions = [.. Enumerable.Range(0, columns).Select(_ => new ColumnDefinition(GridLength.Star))];

        switch (columns)
        {
            case 3:
                Place(DrivesCard, row: 0, column: 0);
                Place(StorageCard, row: 0, column: 1);
                Place(EventsCard, row: 0, column: 2);
                Place(ActivityCard, row: 1, column: 0, span: 2);
                Place(HealthCards, row: 1, column: 2);
                break;

            case 2:
                Place(DrivesCard, row: 0, column: 0);
                Place(StorageCard, row: 0, column: 1);
                Place(ActivityCard, row: 1, column: 0, span: 2);
                Place(EventsCard, row: 2, column: 0);
                Place(HealthCards, row: 2, column: 1);
                break;

            default:
                Place(DrivesCard, row: 0, column: 0);
                Place(StorageCard, row: 1, column: 0);
                Place(EventsCard, row: 2, column: 0);
                Place(ActivityCard, row: 3, column: 0);
                Place(HealthCards, row: 4, column: 0);
                break;
        }
    }

    private static void Place(View card, int row, int column, int span = 1)
    {
        Grid.SetRow(card, row);
        Grid.SetColumn(card, column);
        Grid.SetColumnSpan(card, span);
    }
}
