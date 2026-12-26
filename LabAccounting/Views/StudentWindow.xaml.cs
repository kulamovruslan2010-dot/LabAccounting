using System.Collections.ObjectModel;
using System.Windows;
using LabAccounting.Data;
using LabAccounting.Models;
using LabAccounting.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Views;

/// <summary>
/// Личный кабинет студента: свои работы, статусы, оценки и комментарии.
/// Данные только для просмотра; единственное действие — сдать работу на проверку.
/// </summary>
public partial class StudentWindow : Window
{
    private readonly AppDbContext _db = new();
    private readonly StudentService _student;
    private List<SubmissionRow> _rows = new();

    public StudentWindow()
    {
        InitializeComponent();
        _student = new StudentService(_db);

        Load();
        Closed += (_, _) => _db.Dispose();
    }

    private void Load()
    {
        try
        {
            _rows = _student.GetRows(AuthService.CurrentUser.Id);
            WorksGrid.ItemsSource = new ObservableCollection<SubmissionRow>(_rows);

            InfoBox.Text = $"{AuthService.CurrentUser.FullName}   •   Группа: " +
                           (_rows.FirstOrDefault()?.GroupName ?? "—");

            var grades = _rows.Where(r => r.Grade != null).Select(r => r.Grade.Value).ToList();
            StatsBox.Text =
                "Средний балл: " + (grades.Count > 0 ? grades.Average().ToString("0.0") : "нет оценок") +
                "   •   Просрочено работ: " + _rows.Count(r => r.IsOverdue);
        }
        catch (SqlException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка базы данных",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (WorksGrid.SelectedItem is not SubmissionRow row)
        {
            MessageBox.Show("Выберите работу в таблице.");
            return;
        }

        if (row.Status != (byte)SubmissionStatus.NotSubmitted)
        {
            MessageBox.Show("Эта работа уже сдана.");
            return;
        }

        try
        {
            // Сдача выполняется хранимой процедурой: БД сама проверит,
            // что работу нельзя пересдать после принятия.
            _student.Submit(row.StudentId, row.LabWorkId);
            Load();
        }
        catch (SqlException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка базы данных",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Load();
}
