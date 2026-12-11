using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WirelessBatteryMonitor
{
    public sealed class DeviceSettingsForm : Form
    {
        private static readonly string[] DeviceTypes =
        {
            "无线鼠标", "无线键盘", "无线耳机", "游戏手柄", "无线接收器", "其他设备"
        };

        private readonly DeviceManager manager;
        private readonly FlowLayoutPanel devicePanel;
        private readonly Label summaryLabel;
        private readonly List<DeviceEditorRow> rows = new();

        public DeviceSettingsForm(DeviceManager manager)
        {
            this.manager = manager;

            Text = "设备显示设置 - Wireless Battery Monitor";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MinimumSize = new Size(720, 480);
            Size = new Size(820, 620);
            Font = new Font("Segoe UI", 9F);

            var title = new Label
            {
                Text = "设备管理与任务栏显示",
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(18, 16)
            };

            summaryLabel = new Label
            {
                AutoSize = false, Location = new Point(20, 52),
                Size = new Size(750, 36), ForeColor = Color.DimGray,
                Text = "正在读取设备列表……"
            };

            devicePanel = new FlowLayoutPanel
            {
                Location = new Point(20, 94),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Size = new Size(760, 410), AutoScroll = true,
                FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(2)
            };

            var refreshButton = new Button
            {
                Text = "刷新设备", Location = new Point(20, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Size = new Size(100, 34)
            };
            refreshButton.Click += async (s, e) => await RefreshListAsync();

            var selectSupportedButton = new Button
            {
                Text = "全选可读取设备", Location = new Point(130, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Size = new Size(140, 34)
            };
            selectSupportedButton.Click += (s, e) =>
            {
                foreach (var row in rows)
                    if (row.Device.IsSupported) row.ShowCheckBox.Checked = true;
            };

            var selectNoneButton = new Button
            {
                Text = "全不选", Location = new Point(280, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Size = new Size(80, 34)
            };
            selectNoneButton.Click += (s, e) =>
            {
                foreach (var row in rows) row.ShowCheckBox.Checked = false;
            };

            var saveButton = new Button
            {
                Text = "保存设置", Location = new Point(600, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Size = new Size(90, 34), DialogResult = DialogResult.OK
            };
            saveButton.Click += (s, e) => SavePreferences();

            var cancelButton = new Button
            {
                Text = "取消", Location = new Point(700, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Size = new Size(80, 34), DialogResult = DialogResult.Cancel
            };

            Controls.AddRange(new Control[] {
                title, summaryLabel, devicePanel, refreshButton,
                selectSupportedButton, selectNoneButton, saveButton, cancelButton
            });

            AcceptButton = saveButton;
            CancelButton = cancelButton;
            Load += (s, e) => PopulateList();
            Resize += (s, e) =>
            {
                devicePanel.Width = ClientSize.Width - 40;
                devicePanel.Height = ClientSize.Height - 170;
            };
        }

        private async Task RefreshListAsync()
        {
            summaryLabel.Text = "正在扫描设备和电量协议，请稍候……";
            devicePanel.Enabled = false;
            try
            {
                await manager.RefreshAsync();
                PopulateList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "刷新设备失败：" + ex.Message,
                    "设备扫描", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { devicePanel.Enabled = true; }
        }

        private void PopulateList()
        {
            devicePanel.Controls.Clear();
            rows.Clear();

            var devices = manager.GetAllDevices();
            foreach (var device in devices.OrderByDescending(d => d.IsSupported).ThenBy(d => d.DisplayName))
            {
                var row = new DeviceEditorRow(device, devicePanel.ClientSize.Width - 28);
                rows.Add(row);
                devicePanel.Controls.Add(row.Container);
            }

            int supportedCount = devices.Count(d => d.IsSupported);
            summaryLabel.Text =
                $"发现 {devices.Count} 个设备；{supportedCount} 个设备已接入电量读取协议。可修改分类、显示名称及任务栏勾选状态。";
        }

        private void SavePreferences()
        {
            manager.SaveDevicePreferences(rows.Select(row => new DevicePreference
            {
                DeviceId = row.Device.Id,
                CustomName = row.NameTextBox.Text.Trim(),
                DeviceType = row.TypeComboBox.SelectedItem?.ToString() ?? "其他设备",
                ShowInTaskbar = row.ShowCheckBox.Checked
            }).ToList());
        }

        private sealed class DeviceEditorRow
        {
            public BatteryDevice Device { get; }
            public Panel Container { get; }
            public TextBox NameTextBox { get; }
            public ComboBox TypeComboBox { get; }
            public CheckBox ShowCheckBox { get; }

            public DeviceEditorRow(BatteryDevice device, int width)
            {
                Device = device;
                Container = new Panel
                {
                    Width = Math.Max(600, width), Height = 112,
                    BorderStyle = BorderStyle.FixedSingle,
                    Margin = new Padding(2, 2, 2, 8), BackColor = Color.White
                };

                string battery = device.BatteryPercent.HasValue
                    ? device.BatteryPercent.Value + "%" : "--%";

                var originalName = new Label
                {
                    Text = $"{device.Name}      {battery}      {(device.IsSupported ? "可读取电量" : "暂不支持读取")}",
                    Location = new Point(12, 8), Size = new Size(Container.Width - 24, 22),
                    AutoEllipsis = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold)
                };

                var typeLabel = new Label { Text = "设备类型", Location = new Point(12, 43), AutoSize = true };
                TypeComboBox = new ComboBox
                {
                    Location = new Point(82, 39), Size = new Size(150, 26),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                TypeComboBox.Items.AddRange(DeviceTypes);
                TypeComboBox.SelectedItem = DeviceTypes.Contains(device.DeviceType)
                    ? device.DeviceType : "其他设备";

                var nameLabel = new Label { Text = "显示名称", Location = new Point(250, 43), AutoSize = true };
                NameTextBox = new TextBox
                {
                    Location = new Point(310, 39), Size = new Size(220, 26),
                    Text = device.CustomName ?? "", PlaceholderText = device.Name
                };

                ShowCheckBox = new CheckBox
                {
                    Text = "在任务栏显示", Location = new Point(550, 42),
                    AutoSize = true, Checked = device.ShowInTaskbar
                };

                var status = new Label
                {
                    Text = $"原始名称：{device.Name}      {device.ConnectionType}      {device.StatusText}",
                    Location = new Point(12, 78), Size = new Size(Container.Width - 24, 22),
                    ForeColor = Color.DimGray, AutoEllipsis = true
                };

                Container.Controls.AddRange(new Control[] {
                    originalName, typeLabel, TypeComboBox, nameLabel,
                    NameTextBox, ShowCheckBox, status
                });
            }
        }
    }
}
