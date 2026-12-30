using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ControlTemplateTests
{
    [DataTestMethod]
    [DataRow("RttiDiffExplorer.Design.Wpf.Controls.DiamondMark")]
    [DataRow("RttiDiffExplorer.Design.Wpf.Controls.PageHeader")]
    [DataRow("RttiDiffExplorer.Design.Wpf.Controls.StatusBadge")]
    [DataRow("RttiDiffExplorer.Design.Wpf.Controls.EmptyState")]
    public void SharedControlMeasuresAndExposesAnAccessibleName(string typeName)
    {
        WpfTestHost.Run(() =>
        {
            var type = Assembly.Load("RttiDiffExplorer.Design.Wpf").GetType(typeName, throwOnError: true)!;
            var control = (Control)Activator.CreateInstance(type)!;
            control.Measure(new Size(640, 320));

            Assert.IsTrue(control.DesiredSize.Width > 0, typeName);
            Assert.IsTrue(control.DesiredSize.Height > 0, typeName);
            Assert.IsFalse(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)), typeName);
            return true;
        });
    }

    [DataTestMethod]
    [DataRow("Button.Primary")]
    [DataRow("Button.Secondary")]
    [DataRow("Button.Ghost")]
    [DataRow("Button.Destructive")]
    [DataRow("Button.Caption")]
    public void ButtonStylesKeepKeyboardFocusEnabled(string resourceKey)
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var style = (Style)Application.Current.FindResource(resourceKey);
            var button = new Button { Content = "Action" };
            button.Style = style;
            Assert.IsNotNull(button.BorderBrush, $"{resourceKey} must resolve BorderBrush before template creation.");
            button.ApplyTemplate();

            Assert.IsTrue(button.Focusable);
            Assert.IsTrue(button.IsTabStop);
            return true;
        });
    }

    [TestMethod]
    public void CustomSelectionControlsRetainKeyboardAndAutomationSemantics()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var contracts = new (string Key, Type TargetType)[]
            {
                ("Field.ComboBox", typeof(ComboBox)),
                ("Field.ComboBoxItem", typeof(ComboBoxItem)),
                ("Tabs.Control", typeof(TabControl)),
                ("Tabs.Item", typeof(TabItem)),
            };

            foreach (var contract in contracts)
            {
                var style = (Style)Application.Current.FindResource(contract.Key);
                Assert.AreEqual(contract.TargetType, style.TargetType, contract.Key);
            }

            var combo = new ComboBox
            {
                Style = (Style)Application.Current.FindResource("Field.ComboBox"),
                ItemsSource = new[] { "JSON", "HTML" },
            };
            combo.ApplyTemplate();

            var tabs = new TabControl
            {
                Style = (Style)Application.Current.FindResource("Tabs.Control"),
            };
            var tab = new TabItem
            {
                Header = "Old",
                Style = (Style)Application.Current.FindResource("Tabs.Item"),
            };
            tabs.Items.Add(tab);
            tabs.ApplyTemplate();
            tab.ApplyTemplate();

            Assert.IsTrue(combo.Focusable);
            Assert.IsTrue(combo.IsTabStop);
            Assert.AreSame(
                Application.Current.FindResource("Field.ComboBoxItem"),
                combo.ItemContainerStyle);
            Assert.IsNotNull(combo.Template.FindName("PART_Popup", combo) as Popup);
            Assert.IsTrue(tab.Focusable);
            Assert.IsTrue(tab.IsTabStop);
            return true;
        });
    }

    [TestMethod]
    public void AmethystScrollViewerMovesInBothDirectionsForOverflowingContent()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var viewer = new ScrollViewer
            {
                Width = 240,
                Height = 160,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Style = (Style)Application.Current.FindResource("ScrollViewer.Amethyst"),
                Content = new Border { Width = 1200, Height = 900 },
            };

            viewer.Measure(new Size(240, 160));
            viewer.Arrange(new Rect(0, 0, 240, 160));
            viewer.UpdateLayout();
            viewer.ScrollToHorizontalOffset(180);
            viewer.ScrollToVerticalOffset(140);
            viewer.UpdateLayout();

            Assert.IsTrue(viewer.HorizontalOffset > 0);
            Assert.IsTrue(viewer.VerticalOffset > 0);
            return true;
        });
    }

    [TestMethod]
    public void AmethystScrollBarsRetainOrientationAndDirectionalPagingCommands()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var style = (Style)Application.Current.FindResource("ScrollBar.Amethyst");
            foreach (var orientation in new[] { Orientation.Vertical, Orientation.Horizontal })
            {
                var scrollBar = new ScrollBar
                {
                    Orientation = orientation,
                    Style = style,
                    Minimum = 0,
                    Maximum = 100,
                    ViewportSize = 20,
                };
                scrollBar.ApplyTemplate();

                var track = (Track)scrollBar.Template.FindName("PART_Track", scrollBar);
                var decrease = (RepeatButton)scrollBar.Template.FindName("PART_DecreaseButton", scrollBar);
                var increase = (RepeatButton)scrollBar.Template.FindName("PART_IncreaseButton", scrollBar);

                Assert.AreEqual(orientation, track.Orientation);
                Assert.AreEqual(
                    orientation == Orientation.Horizontal ? ScrollBar.PageLeftCommand : ScrollBar.PageUpCommand,
                    decrease.Command);
                Assert.AreEqual(
                    orientation == Orientation.Horizontal ? ScrollBar.PageRightCommand : ScrollBar.PageDownCommand,
                    increase.Command);
            }
            return true;
        });
    }

    [TestMethod]
    public void AmethystGridViewHeaderRetainsNativeColumnResizeGripper()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var header = new GridViewColumnHeader
            {
                Content = "Report",
                Style = (Style)Application.Current.FindResource("Table.GridViewColumnHeader"),
            };
            header.ApplyTemplate();

            var gripper = header.Template.FindName("PART_HeaderGripper", header) as Thumb;
            Assert.IsNotNull(gripper);
            Assert.IsTrue(gripper.Width >= 8);
            Assert.AreEqual(HorizontalAlignment.Right, gripper.HorizontalAlignment);
            Assert.IsTrue(gripper.IsHitTestVisible);
            Assert.IsNotNull(gripper.Template, "The gripper must not fall back to the classic Windows Thumb template.");
            gripper.ApplyTemplate();
            var divider = gripper.Template.FindName("GripperDivider", gripper) as Border;
            Assert.IsNotNull(divider);
            Assert.AreEqual(0, divider.Opacity);
            Assert.AreEqual(Application.Current.FindResource("Brush.Focus"), divider.Background);
            Assert.IsTrue(gripper.Template.Triggers.OfType<Trigger>().Any(trigger =>
                trigger.Property == UIElement.IsMouseOverProperty && Equals(trigger.Value, true)));
            Assert.IsTrue(gripper.Template.Triggers.OfType<Trigger>().Any(trigger =>
                trigger.Property == Thumb.IsDraggingProperty && Equals(trigger.Value, true)));
            return true;
        });
    }

    [TestMethod]
    public void ListSelectionOwnsAFullStretchRowTemplate()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var item = new ListViewItem
            {
                Content = "Selected row",
                Style = (Style)Application.Current.FindResource("Table.ListViewItem"),
                IsSelected = true,
            };
            item.ApplyTemplate();

            var border = item.Template.FindName("RowBorder", item) as Border;
            Assert.IsNotNull(border);
            Assert.AreEqual(HorizontalAlignment.Stretch, border.HorizontalAlignment);
            Assert.AreEqual(VerticalAlignment.Stretch, border.VerticalAlignment);
            Assert.AreEqual(Application.Current.FindResource("Brush.SurfaceRaised"), border.Background);
            return true;
        });
    }

    [TestMethod]
    public void ComboDropDownToggleUsesACompleteCustomTemplate()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var combo = new ComboBox
            {
                Style = (Style)Application.Current.FindResource("Field.ComboBox"),
                ItemsSource = new[] { "All", "JSON" },
            };
            combo.ApplyTemplate();

            var toggle = combo.Template.FindName("DropDownToggle", combo) as ToggleButton;
            Assert.IsNotNull(toggle);
            Assert.IsNotNull(toggle.Template);
            toggle.ApplyTemplate();
            Assert.IsNotNull(toggle.Template.FindName("ToggleSurface", toggle) as Border);
            return true;
        });
    }

    [TestMethod]
    public void CustomSelectionControlsRespondToComboKeysAndTabKeyboardFocus()
    {
        WpfTestHost.Run(() =>
        {
            _ = WpfTestHost.LoadTheme();
            var combo = new ComboBox
            {
                Style = (Style)Application.Current.FindResource("Field.ComboBox"),
                ItemsSource = new[] { "JSON", "HTML" },
                SelectedIndex = 0,
            };
            var tabs = new TabControl
            {
                Style = (Style)Application.Current.FindResource("Tabs.Control"),
                Items =
                {
                    new TabItem { Header = "Old", Style = (Style)Application.Current.FindResource("Tabs.Item") },
                    new TabItem { Header = "New", Style = (Style)Application.Current.FindResource("Tabs.Item") },
                },
            };
            var window = new Window
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                Opacity = 0,
                Width = 480,
                Height = 320,
                Content = new StackPanel { Children = { combo, tabs } },
            };
            window.Show();
            try
            {
                combo.Focus();
                RaiseKey(combo, Key.F4);
                Assert.IsTrue(combo.IsDropDownOpen);
                RaiseKey(combo, Key.Escape);
                Assert.IsFalse(combo.IsDropDownOpen);

                var secondTab = (TabItem)tabs.Items[1];
                Assert.IsTrue(secondTab.Focus());
                Assert.AreEqual(1, tabs.SelectedIndex);
            }
            finally
            {
                window.Close();
            }
            return true;
        });
    }

    private static void RaiseKey(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target);
        Assert.IsNotNull(source);
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key)
        {
            RoutedEvent = Keyboard.KeyDownEvent,
        });
    }
}
