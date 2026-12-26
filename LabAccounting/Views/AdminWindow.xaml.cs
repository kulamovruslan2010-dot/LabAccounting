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
/// Окно администратора: справочники, пользователи, связи, импорт CSV, отчёты.
/// Данные редактируются прямо в таблицах; изменения сохраняются кнопкой "Сохранить".
/// </summary>
public partial class AdminWindow : Window
{
    private readonly AppDbContext _db = new();
    private readonly AdminService _admin;

    private ObservableCollection<Group> _groups;
    private ObservableCollection<LabWork> _works;
    private ObservableCollection<User> _users;
    private ObservableCollection<TeacherGroup> _teacherGroups;
    private ObservableCollection<LookupItem> _teacherItems = new();

    public AdminWindow()
    {
        InitializeComponent();
        _admin = new AdminService(_db);

        RoleColumn.ItemsSource = new ObservableCollection<LookupItem>
        {
            new(1, "Администратор"), new(2, "Преподаватель"), new(3, "Студент")
        };

        LoadGroups();
        LoadLabWorks();
        LoadUsers();
        LoadTeacherGroups();

        foreach (var name in ReportService.ReportNames)
            ReportBox.Items.Add(name);
        ReportBox.SelectedIndex = 0;

        Closed += (_, _) => _db.Dispose();
    }

    // ---------- Группы ----------

    private void LoadGroups()
    {
        _groups = new ObservableCollection<Group>(_admin.GetGroups());
        GroupsGrid.ItemsSource = _groups;
        WorkGroupColumn.ItemsSource = _groups;
        TgGroupColumn.ItemsSource = _groups;
    }

    private void AddGroup_Click(object sender, RoutedEventArgs e)
    {
        var group = new Group();
        _db.Groups.Add(group);
        _groups.Add(group);
        GroupsGrid.SelectedItem = group;
        GroupsGrid.ScrollIntoView(group);
    }

    private void SaveGroups_Click(object sender, RoutedEventArgs e) =>
        Safe(_admin.SaveGroups);

    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        if (GroupsGrid.SelectedItem is not Group group)
        {
            MessageBox.Show("Выберите группу в таблице.");
            return;
        }
        Safe(() =>
        {
            _admin.DeleteGroup(group);
            LoadGroups();
            LoadLabWorks();
        });
    }

    // ---------- Лабораторные работы ----------

    private void LoadLabWorks()
    {
        _works = new ObservableCollection<LabWork>(_admin.GetLabWorks());
        WorksGrid.ItemsSource = _works;
    }

    private void AddWork_Click(object sender, RoutedEventArgs e)
    {
        var work = new LabWork { DueDate = DateTime.Today.AddDays(7) };
        _db.LabWorks.Add(work);
        _works.Add(work);
        WorksGrid.SelectedItem = work;
        WorksGrid.ScrollIntoView(work);
    }

    private void SaveWorks_Click(object sender, RoutedEventArgs e) =>
        Safe(_admin.SaveLabWorks);

    private void DeleteWork_Click(object sender, RoutedEventArgs e)
    {
        if (WorksGrid.SelectedItem is not LabWork work)
        {
            MessageBox.Show("Выберите работу в таблице.");
            return;
        }
        Safe(() =>
        {
            _admin.DeleteLabWork(work);
            LoadLabWorks();
        });
    }

    // ---------- Пользователи ----------

    private void LoadUsers()
    {
        var users = _admin.GetUsers();
        _users = new ObservableCollection<User>(users);
        UsersGrid.ItemsSource = _users;

        var studentItems = new ObservableCollection<LookupItem>(
            _db.Students.Include(s => s.Group)
                .OrderBy(s => s.FullName)
                .Select(s => new LookupItem(s.Id, $"{s.FullName} — {s.Group.Name}"))
                .ToList());

        _teacherItems = new ObservableCollection<LookupItem>(
            users.Where(u => u.Role == UserRole.Teacher)
                .Select(u => new LookupItem(u.Id, $"{u.FullName} (@" + u.Login + ")"))
                .ToList());

        UserStudentColumn.ItemsSource = studentItems;
        TeacherUserColumn.ItemsSource = _teacherItems;
    }

    private void AddUser_Click(object sender, RoutedEventArgs e)
    {
        var user = new User { Role = UserRole.Student, IsActive = true };
        _db.Users.Add(user);
        _users.Add(user);
        UsersGrid.SelectedItem = user;
        UsersGrid.ScrollIntoView(user);
    }

    private void SaveUsers_Click(object sender, RoutedEventArgs e) =>
        Safe(() => _admin.SaveUsers(NewPasswordBox.Text));

    private void ResetPassword_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not User user)
        {
            MessageBox.Show("Выберите пользователя в таблице.");
            return;
        }

        var password = InputDialog.Show(this, "Сброс пароля",
            $"Новый пароль для «{user.Login}» (минимум 5 символов):", "");
        if (password == null) return;

        Safe(() => _admin.ResetPassword(user, password));
    }

    private void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        if (UsersGrid.SelectedItem is not User user)
        {
            MessageBox.Show("Выберите пользователя в таблице.");
            return;
        }

        if (MessageBox.Show($"Удалить пользователя «{user.Login}»?",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        Safe(() =>
        {
            _admin.DeleteUser(user);
            LoadUsers();
        });
    }

    // ---------- Преподаватели — группы ----------

    private void LoadTeacherGroups()
    {
        _teacherGroups = new ObservableCollection<TeacherGroup>(_admin.GetTeacherGroups());
        TeacherGroupsGrid.ItemsSource = _teacherGroups;
    }

    private void AddTeacherGroup_Click(object sender, RoutedEventArgs e)
    {
        var link = new TeacherGroup
        {
            TeacherUserId = _teacherItems.FirstOrDefault()?.Id ?? 0,
            GroupId = _groups.FirstOrDefault()?.Id ?? 0
        };
        _db.TeacherGroups.Add(link);
        _teacherGroups.Add(link);
        TeacherGroupsGrid.SelectedItem = link;
        TeacherGroupsGrid.ScrollIntoView(link);
    }

    private void SaveTeacherGroups_Click(object sender, RoutedEventArgs e) =>
        Safe(() =>
        {
            _admin.SaveTeacherGroups();
            LoadTeacherGroups();
        });

    private void DeleteTeacherGroup_Click(object sender, RoutedEventArgs e)
    {
        if (TeacherGroupsGrid.SelectedItem is not TeacherGroup link)
        {
            MessageBox.Show("Выберите связь в таблице.");
            return;
        }
        Safe(() =>
        {
            _db.TeacherGroups.Remove(link);
            _db.SaveChanges();
            LoadTeacherGroups();
        });
    }

    // ---------- Импорт CSV ----------

    private void BrowseCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
            CsvPathBox.Text = dlg.FileName;
    }

    private void ImportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CsvPathBox.Text))
        {
            MessageBox.Show("Сначала выберите CSV-файл.");
            return;
        }

        Safe(() =>
        {
            var result = CsvImportService.Import(CsvPathBox.Text);
            ImportResultBox.Text = result.BuildReport();

            // Списки студентов и групп могли обновиться — перечитываем.
            LoadGroups();
            LoadUsers();
        });
    }

    // ---------- Отчёты ----------

    private void ShowReport_Click(object sender, RoutedEventArgs e)
    {
        Safe(() =>
        {
            var table = ReportService.Load(ReportBox.SelectedItem?.ToString() ?? ReportService.GroupPerformance);
            ReportGrid.ItemsSource = table.DefaultView;
        });
    }

    // ---------- Обработка ошибок ----------

    /// <summary>Единый перехват ошибок: сообщения БД и валидации показываются пользователю.</summary>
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
