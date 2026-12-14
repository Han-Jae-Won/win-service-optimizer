namespace WinServiceOptimizer;

public sealed class MainForm : Form
{
    private readonly List<ServiceInfo> _catalog;
    private readonly ListView _list = new();
    private readonly Button _applyButton = new();
    private readonly Button _restoreButton = new();
    private readonly Button _refreshButton = new();
    private readonly Label _status = new();

    public MainForm()
    {
        _catalog = ServiceCatalog.Load();

        Text = "윈도우 서비스 최적화";
        Font = new Font("맑은 고딕", 10F);
        Size = new Size(1000, 680);
        MinimumSize = new Size(800, 500);
        StartPosition = FormStartPosition.CenterScreen;

        var guide = new Label
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(12, 10, 12, 0),
            Text = "끌 서비스를 체크한 뒤 [최적화 실행]을 누르세요.\n" +
                   "문제가 생기면 [원래대로 되돌리기]를 누르면 처음 상태로 돌아갑니다.",
        };

        _list.Dock = DockStyle.Fill;
        _list.View = View.Details;
        _list.CheckBoxes = true;
        _list.FullRowSelect = true;
        _list.GridLines = true;
        _list.Columns.Add("서비스", 280);
        _list.Columns.Add("현재 상태", 150);
        _list.Columns.Add("끄면 생기는 일", 300);
        _list.Columns.Add("이럴 때 끄세요", 230);

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
        };
        SetupButton(_applyButton, "최적화 실행", OnApply);
        SetupButton(_restoreButton, "원래대로 되돌리기", OnRestore);
        SetupButton(_refreshButton, "새로고침", (_, _) => LoadList(keepChecks: true));
        bottom.Controls.AddRange(new Control[] { _applyButton, _restoreButton, _refreshButton });

        _status.Dock = DockStyle.Bottom;
        _status.Height = 28;
        _status.Padding = new Padding(12, 4, 12, 0);

        Controls.Add(_list);
        Controls.Add(guide);
        Controls.Add(_status);
        Controls.Add(bottom);

        LoadList(keepChecks: false);
    }

    private static void SetupButton(Button b, string text, EventHandler onClick)
    {
        b.Text = text;
        b.AutoSize = true;
        b.Padding = new Padding(10, 4, 10, 4);
        b.Click += onClick;
    }

    private void LoadList(bool keepChecks)
    {
        var previous = keepChecks
            ? _list.Items.Cast<ListViewItem>().ToDictionary(i => ((ServiceInfo)i.Tag!).Name, i => i.Checked)
            : new Dictionary<string, bool>();

        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Groups.Clear();
        var safe = new ListViewGroup("안전 — 꺼도 괜찮아요");
        var caution = new ListViewGroup("주의 — 해당 기능을 안 쓸 때만 끄세요");
        _list.Groups.Add(safe);
        _list.Groups.Add(caution);

        // "끄지 마세요" 등급은 목록에 보여 주지 않습니다.
        foreach (var svc in _catalog.Where(s => s.Tier != "never"))
        {
            var state = ServiceManager.ReadState(svc.Name);
            var item = new ListViewItem(svc.Display)
            {
                Tag = svc,
                Group = svc.Tier == "safe" ? safe : caution,
            };
            item.SubItems.Add(ServiceManager.Describe(state));
            item.SubItems.Add(svc.Effect);
            item.SubItems.Add(svc.When ?? "");

            if (state is null)
            {
                item.ForeColor = SystemColors.GrayText;
                item.Checked = false;
            }
            else
            {
                item.Checked = previous.TryGetValue(svc.Name, out var c) ? c : svc.DefaultOn;
            }
            _list.Items.Add(item);
        }
        _list.EndUpdate();

        _restoreButton.Enabled = ServiceManager.HasBackup;
        _status.Text = ServiceManager.HasBackup
            ? "되돌릴 수 있는 백업이 있습니다."
            : "아직 바꾼 서비스가 없습니다.";
    }

    private async void OnApply(object? sender, EventArgs e)
    {
        var chosen = _list.CheckedItems.Cast<ListViewItem>()
            .Select(i => (ServiceInfo)i.Tag!)
            .ToList();
        if (chosen.Count == 0)
        {
            MessageBox.Show("끌 서비스를 하나 이상 체크해 주세요.", Text);
            return;
        }

        var answer = MessageBox.Show(
            $"서비스 {chosen.Count}개를 끕니다. 현재 상태는 자동으로 백업됩니다.\n계속할까요?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        await RunBusy("서비스를 끄는 중입니다...", () => ServiceManager.Disable(chosen));
    }

    private async void OnRestore(object? sender, EventArgs e)
    {
        var answer = MessageBox.Show(
            "바꿨던 서비스를 모두 처음 상태로 되돌립니다.\n계속할까요?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        await RunBusy("원래대로 되돌리는 중입니다...", ServiceManager.Restore);
    }

    private async Task RunBusy(string message, Func<List<string>> work)
    {
        SetButtons(false);
        _status.Text = message;
        UseWaitCursor = true;
        try
        {
            var results = await Task.Run(work);
            MessageBox.Show(string.Join("\n", results), "결과");
        }
        catch (Exception ex)
        {
            ServiceManager.Log($"오류: {ex}");
            MessageBox.Show($"오류가 발생했습니다.\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            SetButtons(true);
            LoadList(keepChecks: true);
        }
    }

    private void SetButtons(bool enabled)
    {
        _applyButton.Enabled = enabled;
        _restoreButton.Enabled = enabled && ServiceManager.HasBackup;
        _refreshButton.Enabled = enabled;
    }
}
