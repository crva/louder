using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Louder
{
    class MainForm : Form
    {
        const int NormalVolume = 100;
        const int MaxVolume = 400;
        const int IconSize = 20;
        const int IconMargin = 3;

        readonly Timer statusTimer = new Timer { Interval = 300 };
        TargetApp selectedApp;
        Booster booster;

        readonly ComboBox appList = new ComboBox
        {
            Bounds = new Rectangle(16, 16, 308, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = IconSize + 2 * IconMargin,
            AccessibleName = "App to boost"
        };

        readonly Label percentage = new Label
        {
            Bounds = new Rectangle(16, 54, 308, 36),
            Font = new Font("Segoe UI", 16),
            TextAlign = ContentAlignment.MiddleCenter
        };

        readonly TrackBar slider = new TrackBar
        {
            Bounds = new Rectangle(8, 92, 324, 45),
            Minimum = NormalVolume,
            Maximum = MaxVolume,
            SmallChange = 10,
            LargeChange = 50,
            TickFrequency = 50,
            Enabled = false,
            AccessibleName = "Boost percentage"
        };

        readonly Label status = new Label
        {
            Bounds = new Rectangle(16, 140, 308, 24),
            TextAlign = ContentAlignment.MiddleCenter
        };

        public MainForm()
        {
            Text = "Louder";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 9);
            ClientSize = new Size(340, 174);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Controls.AddRange(new Control[] { appList, percentage, slider, status });

            appList.DrawItem += DrawApp;
            appList.DropDown += delegate { RefreshApps(); };
            appList.SelectedIndexChanged += delegate { SelectApp(appList.SelectedItem as TargetApp); };
            slider.ValueChanged += delegate { ApplyBoost(); };
            statusTimer.Tick += delegate { ShowStatus(); };
            statusTimer.Start();

            RefreshApps();
            ApplyBoost();
            ShowStatus();
        }

        void RefreshApps()
        {
            var apps = new List<TargetApp>();
            try
            {
                apps = TargetApp.FindAll();
            }
            catch (COMException)
            {
                // No output device is available.
            }
            if (selectedApp != null && !apps.Exists(selectedApp.IsSameAs)) apps.Insert(0, selectedApp);

            appList.BeginUpdate();
            appList.Items.Clear();
            appList.Items.AddRange(apps.ToArray());
            appList.SelectedItem = apps.Find(app => app.IsSameAs(selectedApp));
            appList.EndUpdate();
        }

        void DrawApp(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index >= 0)
            {
                var app = (TargetApp)appList.Items[e.Index];
                var iconBounds = new Rectangle(e.Bounds.X + IconMargin, e.Bounds.Y + (e.Bounds.Height - IconSize) / 2, IconSize, IconSize);
                var textBounds = Rectangle.FromLTRB(iconBounds.Right + IconMargin, e.Bounds.Top, e.Bounds.Right, e.Bounds.Bottom);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(app.Icon, iconBounds);
                TextRenderer.DrawText(e.Graphics, app.ToString(), e.Font, textBounds, e.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            e.DrawFocusRectangle();
        }

        void SelectApp(TargetApp app)
        {
            if (app == null || app.IsSameAs(selectedApp)) return;
            StopBooster();
            slider.Value = NormalVolume;
            slider.Enabled = true;
            selectedApp = app;
            booster = new Booster(app);
            ShowStatus();
        }

        void ApplyBoost()
        {
            percentage.Text = slider.Value + "%";
            if (booster != null) booster.Boost = slider.Value / 100f;
        }

        void ShowStatus()
        {
            status.Text = booster == null ? "Choose an app to boost" : booster.Status;
        }

        void StopBooster()
        {
            if (booster == null) return;
            booster.Dispose();
            booster = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                statusTimer.Dispose();
                StopBooster();
            }
            base.Dispose(disposing);
        }
    }
}
