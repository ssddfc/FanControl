using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class ProfileManagerForm
{
    private void BuildUi()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(Logical(14)),
            BackColor = Color.FromArgb(244, 245, 247),
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(94)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(40)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(26)));

        root.Controls.Add(BuildListArea(), 0, 0);
        root.Controls.Add(BuildEditor(), 0, 1);
        root.Controls.Add(BuildActions(), 0, 2);

        _status.AutoSize = false;
        _status.Dock = DockStyle.Fill;
        _status.AutoEllipsis = true;
        _status.ForeColor = Color.FromArgb(120, 122, 132);
        root.Controls.Add(_status, 0, 3);

        Controls.Add(root);
    }

    private Control BuildListArea()
    {
        TableLayoutPanel area = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.FromArgb(244, 245, 247),
        };
        area.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(22)));
        area.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label hint = new()
        {
            Text = "选中方案后可改名、切换类型；“设为默认”决定下次启动使用的方案。",
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            ForeColor = Color.FromArgb(110, 112, 122),
            Font = new Font("Microsoft YaHei UI", 8.25F),
        };
        area.Controls.Add(hint, 0, 0);

        _list.Dock = DockStyle.Fill;
        _list.IntegralHeight = false;
        _list.BorderStyle = BorderStyle.FixedSingle;
        _list.Font = new Font("Microsoft YaHei UI", 9.5F);
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                UpdateInputs();
            }
        };
        area.Controls.Add(_list, 0, 1);
        return area;
    }

    private Control BuildEditor()
    {
        TableLayoutPanel editor = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 2,
            BackColor = Color.FromArgb(244, 245, 247),
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Logical(120)));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Logical(100)));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(32)));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(32)));

        editor.Controls.Add(Caption("名称"), 0, 0);
        _name.Dock = DockStyle.Fill;
        _name.Margin = new Padding(0, Logical(4), Logical(8), 0);
        editor.Controls.Add(_name, 1, 0);
        editor.SetColumnSpan(_name, 5);

        editor.Controls.Add(Caption("类型"), 0, 1);
        _kind.DropDownStyle = ComboBoxStyle.DropDownList;
        _kind.Items.Add("曲线 (curve)");
        _kind.Items.Add("固定转速 (fixed)");
        _kind.Dock = DockStyle.Fill;
        _kind.Margin = new Padding(0, Logical(2), Logical(8), 0);
        _kind.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _rpm.Enabled = SelectedKind == ProfileKinds.Fixed;
            }
        };
        editor.Controls.Add(_kind, 1, 1);

        editor.Controls.Add(Caption("固定转速 (RPM)"), 2, 1);
        _rpm.Minimum = FanLimits.MinControlRpm;
        _rpm.Maximum = FanLimits.MaxFan0Rpm;
        _rpm.Increment = 50;
        _rpm.DecimalPlaces = 0;
        _rpm.Value = 3000;
        _rpm.Dock = DockStyle.Fill;
        _rpm.Margin = new Padding(0, Logical(2), Logical(8), 0);
        editor.Controls.Add(_rpm, 3, 1);

        Label note = new()
        {
            Text = "曲线方案忽略此值",
            AutoSize = true,
            ForeColor = Color.FromArgb(120, 122, 132),
            Font = new Font("Microsoft YaHei UI", 8.25F),
            Margin = new Padding(0, Logical(7), 0, 0),
        };
        editor.Controls.Add(note, 4, 1);

        return editor;
    }

    private Control BuildActions()
    {
        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.FromArgb(244, 245, 247),
        };

        Button add = MakeButton("新建", AddProfile);
        _rename = MakeButton("重命名", RenameProfile);
        _setDefault = MakeButton("设为默认", SetDefaultProfile);
        _delete = MakeButton("删除", DeleteProfile);
        Button close = MakeButton("关闭", Close);
        close.Margin = new Padding(Logical(24), 0, 0, 0);

        actions.Controls.Add(add);
        actions.Controls.Add(_rename);
        actions.Controls.Add(_setDefault);
        actions.Controls.Add(_delete);
        actions.Controls.Add(close);
        return actions;
    }

    private Button MakeButton(string text, Action onClick)
    {
        Button button = new()
        {
            Text = text,
            Width = Logical(86),
            Height = Logical(28),
            Margin = new Padding(0, 0, Logical(8), 0),
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.FromArgb(80, 82, 92),
        Margin = new Padding(0, Logical(6), Logical(8), 0),
    };

    private int Logical(int value) => LogicalToDeviceUnits(value);
}
