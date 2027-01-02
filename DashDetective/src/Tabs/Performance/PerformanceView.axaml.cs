using Avalonia.Controls;
using DashDetective.Shared;

namespace DashDetective.Tabs.Performance;

public partial class PerformanceView : UserControl {
    public PerformanceView() {
        InitializeComponent();

        // By index: a ColumnDefinition is not a control, so x:Name on one generates no field.
        TextScaleWatch.Watch(this, scale => {
            Classes.Set("stackedReadings", PerformanceRailLayout.StacksReadings(scale));
            Panes.ColumnDefinitions[0].MinWidth = PerformanceRailLayout.MinRailWidth(scale);
        });
    }
}
