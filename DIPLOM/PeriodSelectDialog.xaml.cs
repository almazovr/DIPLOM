// 📁 DIPLOM/PeriodSelectDialog.xaml.cs
using System;
using System.Windows;

namespace DIPLOM
{
    /// <summary>
    /// Диалоговое окно выбора периода для отчётов
    /// </summary>
    public partial class PeriodSelectDialog : Window
    {
        public DateTime DateFrom { get; private set; }
        public DateTime DateTo { get; private set; }

        public PeriodSelectDialog(DateTime defaultFrom, DateTime defaultTo)
        {
            InitializeComponent();
            DatePickerFrom.SelectedDate = defaultFrom;
            DatePickerTo.SelectedDate = defaultTo;
            this.Owner = Application.Current.MainWindow;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnApply_Click(object sender, RoutedEventArgs e)
        {
            // 🔹 Проверка: дата начала
            if (!DatePickerFrom.SelectedDate.HasValue)
            {
                // ✅ ПРАВИЛЬНО: владелец окна — ПЕРВЫЙ аргумент
                MessageBox.Show(this,
                    "⚠️ Выберите дату начала периода",
                    "Внимание",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                DatePickerFrom.Focus();
                return;
            }

            // 🔹 Проверка: дата окончания
            if (!DatePickerTo.SelectedDate.HasValue)
            {
                MessageBox.Show(this,
                    "⚠️ Выберите дату окончания периода",
                    "Внимание",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                DatePickerTo.Focus();
                return;
            }

            DateFrom = DatePickerFrom.SelectedDate.Value.Date;
            DateTo = DatePickerTo.SelectedDate.Value.Date;

            // 🔹 Проверка: порядок дат
            if (DateFrom > DateTo)
            {
                MessageBox.Show(this,
                    $"⚠️ Некорректный период:\n\n" +
                    $"Дата начала ({DateFrom:dd.MM.yyyy}) не может быть позже даты окончания ({DateTo:dd.MM.yyyy})",
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            // 🔹 Проверка: период не больше 1 года
            if ((DateTo - DateFrom).TotalDays > 365)
            {
                var result = MessageBox.Show(this,
                    $"⚠️ Выбран очень большой период: {(DateTo - DateFrom).TotalDays:N0} дней.\n\n" +
                    $"Продолжить?",
                    "Подтверждение",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                    return;
            }

            DialogResult = true;
            Close();
        }
    }
}