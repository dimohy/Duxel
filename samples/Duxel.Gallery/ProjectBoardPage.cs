using System.Globalization;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class ProjectBoardPage : IObserverPage, IObserverNaturalPage
{
    internal const string PageTitle = "Project board";
    private readonly CompareInfo _comparison = CultureInfo.GetCultureInfo(GalleryText.RegionalCultureName).CompareInfo;
    private readonly string _all = GalleryText.Get("All tasks");
    private readonly string _open = GalleryText.Get("Open tasks");
    private readonly string _done = GalleryText.Get("Completed tasks");
    private readonly UiSelectOption[] _owners = Choices("Hana Kim", "Seo-jun Lee", "Ji-woo Park");
    private readonly UiSelectOption[] _priorities = Choices("High priority", "Normal priority", "Low priority");
    private readonly UiSelectOption[] _statuses = Choices("To do", "In progress", "Complete");
    private readonly List<ProjectTask> _tasks = [];
    private readonly Queue<string> _activity = new();
    private readonly Stack<(string Key, ProjectTask? Before)> _history = new();
    private readonly UiState<bool> _showCards = new(false);
    private readonly UiState<(bool Cards, bool Stack, int Revision)> _view = new(default);
    private int _revision;
    private IReadOnlyList<ProjectTask> _visible = [];
    private readonly UiState<string> _results = new(string.Empty);
    private readonly UiState<string> _activityText = new(string.Empty);
    private readonly UiState<string> _draftName = new(string.Empty);
    private readonly UiState<string> _draftNotes = new(string.Empty);
    private readonly UiState<string?> _draftOwner = new("0");
    private readonly UiState<string?> _draftPriority = new("1");
    private readonly UiState<string?> _draftStatus = new("0");
    private readonly UiState<string> _editorHeading = new(string.Empty);
    private readonly UiState<string> _formMessage = new(string.Empty);
    private readonly UiDataGrid<ProjectTask> _grid;
    private readonly UiFluentOverlayDrawer _editor;
    private readonly UiFluentInput _titleInput;
    private readonly UiWidget _root;
    private string _query = string.Empty;
    private string _filter;
    private int _nextTaskId = 1;
    private int _completed;
    private int _inProgress;
    private string? _editingKey;

    public ProjectBoardPage()
    {
        Seed("Draft the release notes", 0, Priority.High, TaskStatus.InProgress, "Describe the changes people will see in the gallery.");
        Seed("Verify the Linux build", 1, Priority.High, TaskStatus.ToDo, "Run the sample from a clean package cache.");
        Seed("Review the onboarding copy", 2, Priority.Normal, TaskStatus.ToDo);
        Seed("Prepare the demo data", 0, Priority.Normal, TaskStatus.Complete);
        Seed("Capture the gallery preview", 2, Priority.Normal, TaskStatus.InProgress);
        Seed("Check the package versions", 1, Priority.High, TaskStatus.Complete);
        Seed("Update the keyboard guide", 0, Priority.Low, TaskStatus.ToDo);

        _filter = _all;
        _grid = Fluent.DataGrid(_tasks, task => task.Key,
        [
            new(GalleryText.Get("Task name"), task => task.Name, 2.8f, (left, right) => Compare(left.Name, right.Name)),
            new(GalleryText.Get("Owner"), task => _owners[task.Owner].Text, 1.6f,
                (left, right) => Compare(_owners[left.Owner].Text, _owners[right.Owner].Text)),
            new(GalleryText.Get("Priority"), task => _priorities[(int)task.Priority].Text, 1.45f,
                (left, right) => left.Priority.CompareTo(right.Priority)),
            new(GalleryText.Get("Status"), task => _statuses[(int)task.Status].Text, 1.35f,
                (left, right) => left.Status.CompareTo(right.Status))
        ], new(Width: 1000, Height: 280, RowHeight: 35, Selection: UiDataGridSelection.Single));
        _grid.AccessibleName = GalleryText.Get("Release tasks");
        _grid.SelectionChanged += UpdateSelection;
        var searchLabel = GalleryText.Get("Find a task");
        var search = Fluent.SearchBox(searchLabel, new UiBinding<string>(() => _query, value =>
        {
            _query = value;
            UpdateResults();
        }), options: new(Width: 260, Placeholder: searchLabel, ClearLabel: GalleryText.Get("Clear search")));
        var filter = Fluent.TabList(GalleryText.Get("Task status filter"), [_all, _open, _done],
            new UiBinding<string?>(() => _filter, value =>
            {
                _filter = value ?? _all;
                UpdateResults();
            }));
        var progress = Fluent.ProgressBar(() => new(_completed, _tasks.Count));
        progress.AccessibleName = GalleryText.Get("Release progress");
        progress.Size = new(640, 6);
        var summary = Dux.Wrap(new(Spacing: 10, RunSpacing: 8),
            Metric(GalleryText.Get("Open tasks"), () => _tasks.Count - _completed),
            Metric(GalleryText.Get("In progress"), () => _inProgress),
            Metric(GalleryText.Get("Completed tasks"), () => _completed));

        var taskName = GalleryText.Get("Task name");
        _titleInput = Fluent.Input(taskName, _draftName.Binding, 80, 320);
        var fields = Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Fluent.Title3(() => _editorHeading.Value),
            Field(GalleryText.Get("Task name"), _titleInput),
            Field(GalleryText.Get("Owner"), Fluent.Dropdown(GalleryText.Get("Owner"), _draftOwner.Binding, _owners, new(Width: 320))),
            Field(GalleryText.Get("Priority"), Fluent.Dropdown(GalleryText.Get("Priority"), _draftPriority.Binding, _priorities, new(Width: 320))),
            Field(GalleryText.Get("Status"), Fluent.Dropdown(GalleryText.Get("Status"), _draftStatus.Binding, _statuses, new(Width: 320))),
            Field(GalleryText.Get("Notes"), Fluent.Textarea(GalleryText.Get("Notes"), _draftNotes.Binding, 600, 320, 86)),
            Fluent.Body1(() => _formMessage.Value));
        _editor = Fluent.OverlayDrawer(new UiDrawerHeader(GalleryText.Get("Task details")),
            new UiDrawerBody(fields), new UiDrawerFooter(
                [Fluent.Button(GalleryText.Get("Save task"), SaveTask), Fluent.Button(GalleryText.Get("Cancel"), CloseEditor)]),
            new(Position: UiDrawerPosition.End, Extent: 400, CloseLabel: GalleryText.Get("Close")));

        var actions = Dux.Wrap(new(Spacing: 10, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
            Fluent.Button(GalleryText.Get("Add task"), () => EditTask(null)),
            Fluent.Button(GalleryText.Get("Undo change"), Undo),
            search, Fluent.Switch(GalleryText.Get("Board view"), _showCards.Binding));
        var table = Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                Fluent.Button(GalleryText.Get("Edit selected task"), () => WithSelection(EditTask)),
                Fluent.Button(GalleryText.Get("Complete selected task"), () => WithSelection(CompleteTask))),
            _grid, Fluent.Caption1(() => _results.Value));
        _root = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Dux.Wrap(new(Spacing: 12, RunSpacing: 6, Alignment: UiMainAxisAlignment.SpaceBetween, CrossAlignment: UiWrapCrossAlignment.Center),
                Fluent.Title3(GalleryText.Get("Release checklist")),
                Fluent.Body1(() => GalleryText.Format("{0} of {1} tasks complete", _completed, _tasks.Count))),
            progress, summary, Fluent.Divider(), actions, filter, new TaskView(this, table), Fluent.Divider(),
            Fluent.Subtitle2(GalleryText.Get("Recent activity")), Fluent.Body1(() => _activityText.Value));
        Record(GalleryText.Get("The team prepared the demo data and checked the package versions."));
        UpdateResults();
    }

    public string Title => PageTitle;
    public string Description => "Sort release tasks in the table. Switch to the board to move a card, edit its details or undo a change.";
    UiWidget IObserverNaturalPage.MeasureRoot => _root;
    // A control earlier in the column may change the view during painting. Keep the layout
    // measured for that frame and commit the new selection before the next measurement.
    public void PrepareContent(UiImmediateContext ui) =>
        _view.Value = (_showCards.Value, ui.GetContentRegionAvail().X < 780, _revision);
    public void Render(UiImmediateContext ui) => _root.Render(ui);
    public void RenderOverlays(UiImmediateContext ui) => _editor.Render(ui);
    public void Dispose()
    {
        _root.Dispose();
        _editor.Dispose();
    }

    private sealed class TaskView(ProjectBoardPage page, UiWidget table) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context)
        {
            // Retain the table's sort order, selection and scroll offset while the cards are visible.
            var grid = context.Child("table", () => table);
            var (cards, stack, revision) = context.Watch(page._view);
            if (!cards) return grid;
            return context.Child($"cards-{revision}-{stack}", () => page.Board(stack));
        }
    }

    private UiWidget Board(bool stack)
    {
        if (_visible.Count == 0)
            return Fluent.Body1(GalleryText.Get("No tasks match these filters."));
        var lanes = Enum.GetValues<TaskStatus>().Select(status =>
        {
            var cards = _visible.Where(task => task.Status == status).OrderBy(task => task.Priority).Select(TaskCard).ToList();
            var count = cards.Count;
            if (count == 0)
                cards.Add(Fluent.Caption1(GalleryText.Get("No tasks in this column.")));
            return (UiWidget)Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                [Dux.Row(new(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Fluent.Subtitle2(_statuses[(int)status].Text), Fluent.CounterBadge(() => new(count))), .. cards]);
        }).ToArray();
        return stack
            ? Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch), lanes)
            : Dux.Row(new(Spacing: 14, CrossAxisAlignment: UiCrossAxisAlignment.Start), lanes.Select(lane => Dux.Expanded(lane)).ToArray());
    }

    private UiWidget TaskCard(ProjectTask task)
    {
        var owner = _owners[task.Owner].Text;
        var next = task.Status switch
        {
            TaskStatus.ToDo => TaskStatus.InProgress,
            TaskStatus.InProgress => TaskStatus.Complete,
            _ => TaskStatus.ToDo
        };
        var action = GalleryText.Get(next switch
        {
            TaskStatus.InProgress => "Start task",
            TaskStatus.Complete => "Mark complete",
            _ => "Reopen task"
        });
        var move = Fluent.Button(action, () => ChangeStatus(task, next));
        move.AccessibleName = GalleryText.Format("{0} · {1}", action, task.Name);
        var edit = Fluent.Button(GalleryText.Get("Edit"), () => EditTask(task));
        edit.AccessibleName = GalleryText.Format("Edit {0}", task.Name);
        var color = task.Priority switch { Priority.High => UiBadgeColor.Danger, Priority.Low => UiBadgeColor.Informative, _ => UiBadgeColor.Brand };
        return Fluent.Card(task.Name, Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Dux.Wrap(new(Spacing: 7, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                Fluent.Avatar(owner, new(UiAvatarSize.Size24, Color: UiAvatarColor.Colorful)), Fluent.Caption1(owner),
                Fluent.Badge(_priorities[(int)task.Priority].Text, new(Appearance: UiBadgeAppearance.Tint, Color: color))),
            new UiInlineText([new(task.Name)]),
            Dux.Wrap(new(Spacing: 6, RunSpacing: 6), move, edit)), new(Appearance: UiCardAppearance.Outline));
    }

    private static UiSelectOption[] Choices(params string[] labels) =>
        labels.Select((label, index) => new UiSelectOption(index.ToString(CultureInfo.InvariantCulture), GalleryText.Get(label))).ToArray();

    private int Compare(string left, string right) => _comparison.Compare(left, right, CompareOptions.IgnoreCase);

    private static UiWidget Field(string title, UiWidget input) =>
        Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Fluent.Caption1(title), input);

    private static UiWidget Metric(string title, Func<int> read) =>
        Fluent.Card(title, Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min),
            Fluent.Caption1(title), Fluent.Title2(() => read().ToString(CultureInfo.CurrentCulture))),
            new(Appearance: UiCardAppearance.Outline, Width: 158));

    private void Seed(string name, int owner, Priority priority, TaskStatus status, string notes = "") =>
        _tasks.Add(new(NewKey(), GalleryText.Get(name), owner, priority, status,
            notes.Length == 0 ? string.Empty : GalleryText.Get(notes)));

    private string NewKey() => (_nextTaskId++).ToString(CultureInfo.InvariantCulture);

    private void WithSelection(Action<ProjectTask> action)
    {
        var task = _tasks.Find(task => _grid.IsSelected(task.Key));
        if (task is not null)
            action(task);
        else
            _results.Value = GalleryText.Get("Select a task in the table first.");
    }

    private void EditTask(ProjectTask? task)
    {
        _editingKey = task?.Key;
        _draftName.Value = task?.Name ?? string.Empty;
        _draftNotes.Value = task?.Notes ?? string.Empty;
        _draftOwner.Value = (task?.Owner ?? 0).ToString(CultureInfo.InvariantCulture);
        _draftPriority.Value = ((int)(task?.Priority ?? Priority.Normal)).ToString(CultureInfo.InvariantCulture);
        _draftStatus.Value = ((int)(task?.Status ?? TaskStatus.ToDo)).ToString(CultureInfo.InvariantCulture);
        _editorHeading.Value = GalleryText.Get(task is null ? "Add task" : "Edit task");
        _formMessage.Value = string.Empty;
        _titleInput.Options = _titleInput.Options with { Invalid = false };
        _editor.Show();
    }

    private void CloseEditor() => _editor.Close();

    private void SaveTask()
    {
        var name = _draftName.Value.Trim();
        if (name.Length == 0)
        {
            _titleInput.Options = _titleInput.Options with { Invalid = true };
            _formMessage.Value = GalleryText.Get("Enter a task name before saving.");
            return;
        }

        var key = _editingKey ?? NewKey();
        var task = new ProjectTask(key, name, ReadChoice(_draftOwner.Value), (Priority)ReadChoice(_draftPriority.Value),
            (TaskStatus)ReadChoice(_draftStatus.Value), _draftNotes.Value.Trim());
        var index = _tasks.FindIndex(task => task.Key == key);
        _history.Push((key, index < 0 ? null : _tasks[index]));
        if (index < 0)
            _tasks.Insert(0, task);
        else
            _tasks[index] = task;
        if (!Matches(task, _query.Trim()) && index < 0)
        {
            _filter = _all;
            _query = string.Empty;
        }
        UpdateResults();
        Record(GalleryText.Format(index < 0 ? "Added {0}." : "Updated {0}.", task.Name));
        _editor.Close();
    }

    private static int ReadChoice(string? key) => int.Parse(key!, CultureInfo.InvariantCulture);

    private void CompleteTask(ProjectTask task)
    {
        if (task.Status == TaskStatus.Complete)
        {
            _results.Value = GalleryText.Get("The selected task is already complete.");
            return;
        }
        ChangeStatus(task, TaskStatus.Complete);
    }

    private void ChangeStatus(ProjectTask task, TaskStatus next)
    {
        _history.Push((task.Key, task));
        _tasks[_tasks.FindIndex(item => item.Key == task.Key)] = task with { Status = next };
        UpdateResults();
        Record(GalleryText.Format("Moved {0} to {1}.", task.Name, _statuses[(int)next].Text));
    }

    private void Undo()
    {
        if (!_history.TryPop(out var change))
        {
            Record(GalleryText.Get("No changes to undo."));
            return;
        }
        var index = _tasks.FindIndex(item => item.Key == change.Key);
        var current = _tasks[index];
        if (change.Before is null)
            _tasks.RemoveAt(index);
        else
            _tasks[index] = change.Before;
        UpdateResults();
        Record(GalleryText.Format("Undid the change to {0}.", current.Name));
    }

    private void Record(string entry)
    {
        if (_activity.Count == 3)
            _activity.Dequeue();
        _activity.Enqueue(entry);
        _activityText.Value = string.Join("\n", _activity.Reverse());
    }

    private bool Matches(ProjectTask task, string query) =>
        (_filter == _all || (task.Status == TaskStatus.Complete) == (_filter == _done)) &&
        (_comparison.IndexOf(task.Name, query, CompareOptions.IgnoreCase) >= 0 ||
         _comparison.IndexOf(_owners[task.Owner].Text, query, CompareOptions.IgnoreCase) >= 0);

    private void UpdateResults()
    {
        var visible = new List<ProjectTask>(_tasks.Count);
        var query = _query.Trim();
        _completed = _inProgress = 0;
        foreach (var task in _tasks)
        {
            if (task.Status == TaskStatus.Complete)
                _completed++;
            else if (task.Status == TaskStatus.InProgress)
                _inProgress++;
            if (Matches(task, query))
                visible.Add(task);
        }
        _visible = visible;
        _grid.SetRows(visible);
        _revision++;
        UpdateSelection();
    }

    private void UpdateSelection() => _results.Value = _grid.RowCount == 0
        ? GalleryText.Get("No tasks match these filters.")
        : GalleryText.Format("{0} tasks shown · {1} selected", _grid.RowCount, _grid.SelectedCount);

    private enum TaskStatus { ToDo, InProgress, Complete }
    private enum Priority { High, Normal, Low }
    private sealed record ProjectTask(string Key, string Name, int Owner, Priority Priority, TaskStatus Status, string Notes);
}
