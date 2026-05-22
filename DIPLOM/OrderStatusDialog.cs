using DIPLOM.Models;
using DIPLOM.Services;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static DIPLOM.Services.ApiService;

namespace DIPLOM;

public class OrderStatusDialog : Window
{
    public int? SelectedStatusId { get; private set; }

    public OrderStatusDialog(System.Collections.Generic.List<OrderStatusDto> statuses, int currentStatusId)
    {
        Title = "✏️ Изменить статус заказа";
        Width = 400;
        Height = 250;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.White;

        var grid = new Grid { Margin = new Thickness(20) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var lblStatus = new TextBlock
        {
            Text = "Выберите новый статус:",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(lblStatus, 0);
        grid.Children.Add(lblStatus);

        var cbStatus = new ComboBox
        {
            Margin = new Thickness(0, 0, 0, 16),
            Padding = new Thickness(6),
            SelectedValuePath = "Id",
            DisplayMemberPath = "Name"
        };
        cbStatus.ItemsSource = statuses;
        cbStatus.SelectedValue = currentStatusId;
        Grid.SetRow(cbStatus, 1);
        grid.Children.Add(cbStatus);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = "Отмена", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.LightGray };
        var btnSave = new Button { Content = "Сохранить", Width = 80, Height = 30, Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)), Foreground = Brushes.White };

        btnCancel.Click += (s, e) => DialogResult = false;
        btnSave.Click += (s, e) =>
        {
            if (cbStatus.SelectedValue is int statusId)
            {
                SelectedStatusId = statusId;
                DialogResult = true;
            }
        };

        btnPanel.Children.Add(btnCancel);
        btnPanel.Children.Add(btnSave);
        Grid.SetRow(btnPanel, 2);
        grid.Children.Add(btnPanel);

        Content = grid;
    }
}