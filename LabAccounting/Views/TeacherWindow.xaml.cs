using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using LabAccounting.Data;
using LabAccounting.Models;
using LabAccounting.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Views;

/// <summary>
/// Окно преподавателя: таблица "студент x работа" по его группам,
/// управление статусами, оценка и комментарии. Просроченные работы подсвечены.
/// </summary>
public partial class TeacherWindow : Window
{
    private readonly AppDbContext _db = new();
    private readonly TeacherService _teacher;
    private readonly List<string> _myGroupNames = new();

    public TeacherWindow()
    {
        InitializeComponent();
        _teacher = new TeacherService(_db);

        // Фильтр групп: преподаватель видит только закреплённые за ним группы.
        GroupFilter.Items.Add(new LookupItem(0, "Все группы"));
        foreach (var g in _teacher.GetTeacherGroups(AuthService.CurrentUser.Id))
        {
            GroupFilter.Items.Add(new LookupItem(g.Id, g.Name));
            _myGroupNames.Add(g.Name);
        }
        GroupFilter.SelectedIndex = 0;

        foreach (var name in ReportService.ReportNames)
            ReportBox.Items.Add(name);
        ReportBox.SelectedIndex = 0;

        LoadRows();
        Closed += (_, _) => _db.Dispose();
    }

    private int? SelectedGroupId
    {
        get
        {
            if (GroupFilter.SelectedItem is LookupItem item && item.Id > 0)
                return item.Id;
            return null;
        }
    }

    private void LoadRows() =>
        WorksGrid.ItemsSource = new ObservableCollection<SubmissionRow>(
            _teacher.GetRows(AuthService.CurrentUser.Id, SelectedGroupId));

    private void GroupFilter_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
        LoadRows();

    private void Refresh_Click(object sender, RoutedEventArgs e) =>
        Safe(LoadRows);

    private SubmissionRow SelectedRow() =>
        WorksGrid.SelectedItem as SubmissionRow;

    // ---------- Статусы ----------

    private void Review_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedRow();
        if (row == null) { MessageBox.Show("Выберите строку в таблице."); return; }

        Safe(() =>
        {
            if (row.SubmissionId == null)
                _teacher.Submit(row.StudentId, row.LabWorkId);   // создаёт сдачу в статусе "На проверке"
            else
                _teacher.SetStatus(row.SubmissionId.Value, SubmissionStatus.OnReview);
            LoadRows();
        });
    }

    private void Accept_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedRow();
        if (row == null) { MessageBox.Show("Выберите строку в таблице."); return; }

        Safe(() =>
        {
            _teacher.Accept(row);
            LoadRows();
        });
    }

    private void Reject_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedRow();
        if (row == null) { MessageBox.Show("Выберите строку в таблице."); return; }
        if (row.SubmissionId == null)
        {
            MessageBox.Show("Работа ещё не сдавалась — статус менять не нужно.");
            return;
        }

        Safe(() =>
        {
            _teacher.SetStatus(row.SubmissionId.Value, SubmissionStatus.NotSubmitted);
            LoadRows();
        });
    }

    // ---------- Оценка и комментарий ----------

    private void Grade_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedRow();
        if (row == null) { MessageBox.Show("Выберите строку в таблице."); return; }
        if (row.Status != (byte)SubmissionStatus.Accepted)
        {
            MessageBox.Show("Оценку можно выставить только после статуса «Принята».");
            return;
        }

        var gradeText = InputDialog.Show(this, "Оценка",
            $"Оценка для «{row.StudentName}» — «{row.WorkTitle}» (от 2 до 5):", "");
        if (gradeText == null) return;

        if (!int.TryParse(gradeText, out int grade) || grade is < 2 or > 5)
        {
            MessageBox.Show("Оценка должна быть числом от 2 до 5.");
            return;
        }

        var comment = InputDialog.Show(this, "Комментарий",
            "Комментарий преподавателя (необязательно):", row.Comment ?? "");
        if (comment == null) return;

        Safe(() =>
        {
            _teacher.Grade(row, grade, comment);
            LoadRows();
        });
    }

    private void Comment_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedRow();
        if (row == null) { MessageBox.Show("Выберите строку в таблице."); return; }

        var comment = InputDialog.Show(this, "Комментарий",
            $"Комментарий к работе «{row.WorkTitle}» студента {row.StudentName}:", row.Comment ?? "");
        if (comment == null) return;

        Safe(() =>
        {
            _teacher.SetComment(row, comment);
            LoadRows();
        });
    }

    // ---------- Отчёты ----------

    private void ShowReport_Click(object sender, RoutedEventArgs e)
    {
        Safe(() =>
        {
            var table = ReportService.Load(ReportBox.SelectedItem?.ToString() ?? ReportService.GroupPerformance,
                                           _myGroupNames);
            ReportGrid.ItemsSource = table.DefaultView;
        });
    }

    // ---------- Обработка ошибок ----------

    private void Safe(Action action)
    {
        try
        {
            action();
        }
        catch (SqlException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка базы данных",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (DbUpdateException ex)
        {
            MessageBox.Show(ex.InnerException?.Message ?? ex.Message, "Ошибка сохранения",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Проверьте данные",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
