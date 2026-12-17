using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ClaudeTrafficLight
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly CheckBox[] _checks = new CheckBox[22];
        private Label _hookStatus;
        private Button _hookBtn;
        private Label _updateStatus;
        private Button _updateBtn;
        private Label _feishuStatus;
        private Label _qmsgStatus;
        private Label _smtpStatus;
        private Rectangle _btnClose;
        private bool _hotClose;
        private float _scale = 1f;
        private UiFonts _fonts = Ui.Fonts(1f);
        private UpdateInfo _pending;
        private ComboBox _updateEvery;
        private ComboBox _uiScale;
        private Panel _scroll;
        private int _restoreScrollY = -1;
        private int _activePage = 0;
        private bool _resettingTemplate;
        public event Action UiScaleChanged;
        private readonly List<SessionInfo> _sessions;
        private readonly Func<SessionInfo, string> _nameProvider;

        /// <summary>手动检查发现了新版本：通知主窗口点红点。</summary>
        public event Action<UpdateInfo> UpdateFound;

        private int Px(int v) { return (int)Math.Round(v * _scale); }

        private int HeaderH { get { return Px(46); } }

        private void SetScale(float scale)
        {
            if (scale < 0.5f) scale = 0.5f;
            _scale = scale;
            _fonts = Ui.Fonts(scale);
        }

        /// <summary>DPI 变了：位置、字号和标准控件都要按新比例重建。</summary>
        private void Rebuild()
        {
            SuspendLayout();
            Control[] old = new Control[Controls.Count];
            Controls.CopyTo(old, 0);
            Controls.Clear();
            for (int i = 0; i < old.Length; i++)
            {
                try { old[i].Dispose(); } catch { }
            }
            BuildUi();
            ResumeLayout(true);
            Invalidate(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            float sc = Win32.DpiForWindow(Handle, DeviceDpi) / 96f * Ui.ManualFactor;
            if (Math.Abs(sc - _scale) > 0.01f)
            {
                SetScale(sc);
                Rebuild();
            }
            FitToScreen();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                if (_scroll != null) _scroll.AutoScrollPosition = new Point(0, 0);
            }
            catch { }
        }

        /// <summary>窗口比屏幕还高时缩小窗口（内容由滚动面板兜住）。</summary>
        private void FitToScreen()
        {
            try
            {
                Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
                int maxH = wa.Height - Px(16);
                if (Height > maxH) Height = Math.Max(Px(240), maxH);
                if (Top + Height > wa.Bottom) Top = wa.Bottom - Height;
                if (Top < wa.Top) Top = wa.Top;
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_DPICHANGED)
            {
                int dpi = Win32.DpiOfWParam(m.WParam);
                Win32.RECT r = Win32.RectOfLParam(m.LParam);

                SetScale(dpi / 96f * Ui.ManualFactor);
                Rebuild();
                Bounds = new Rectangle(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                FitToScreen();
                Log.Write("settings dpi -> " + dpi + " size=" + Width + "x" + Height);

                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        public SettingsForm(AppSettings settings, UpdateInfo pending,
                            List<SessionInfo> sessions, Func<SessionInfo, string> nameProvider)
        {
            _settings = settings;
            _pending = pending;
            _sessions = sessions ?? new List<SessionInfo>();
            _nameProvider = nameProvider;
            _scale = Ui.Scale * Ui.ManualFactor;
            _fonts = Ui.Fonts(_scale);

            Text = "设置";
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            TopMost = _settings.TopMost;

            BuildUi();
        }

        private void BuildUi()
        {
            MinimumSize = Size.Empty;
            MaximumSize = Size.Empty;
            ClientSize = new Size(Px(470), Px(870));

            // 顶部页签（固定不滚动）
            int tabH = Px(38);
            BuildTabs(HeaderH, tabH);

            // 内容放进可滚动面板：手动放大时 1080p 也放得下
            _scroll = new Panel();
            _scroll.Location = new Point(0, HeaderH + tabH);
            _scroll.Size = new Size(ClientSize.Width, ClientSize.Height - HeaderH - tabH);
            _scroll.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _scroll.AutoScroll = true;
            _scroll.AutoScrollMinSize = new Size(0, Px(40));
            _scroll.BackColor = Ui.Bg;
            Controls.Add(_scroll);

            int x = Px(24);
            int y = Px(12);
            int step = Px(30);

            if (_activePage == 0)
            {
            AddIntro("窗口外观、提示行为、开机自启与隐私等基础设置", x, y);
            y += Px(24);
            _checks[0] = AddCheck("窗口总在最前", x, y, _settings.TopMost, delegate { _settings.TopMost = _checks[0].Checked; Save(); });
            y += step;
            _checks[1] = AddCheck("需要你回答时提示", x, y, _settings.NotifyNeeds, delegate { _settings.NotifyNeeds = _checks[1].Checked; Save(); });
            y += step;
            _checks[2] = AddCheck("完成时提示", x, y, _settings.NotifyDone, delegate { _settings.NotifyDone = _checks[2].Checked; Save(); });
            y += step;
            _checks[3] = AddCheck("出错时提示", x, y, _settings.NotifyError, delegate { _settings.NotifyError = _checks[3].Checked; Save(); });
            y += step;
            _checks[4] = AddCheck("提示音", x, y, _settings.Sound, delegate { _settings.Sound = _checks[4].Checked; Save(); });
            y += step;
            _checks[5] = AddCheck("开机自启", x, y, _settings.AutoStart, delegate { _settings.AutoStart = _checks[5].Checked; Save(); });
            y += step;
            _checks[6] = AddCheck("显示已结束的会话（最近 30 分钟）", x, y, _settings.ShowOffline, delegate { _settings.ShowOffline = _checks[6].Checked; Save(); });
            y += step;
            _checks[7] = AddCheck("按状态排序（需要你的排最前）", x, y, _settings.SortByState, delegate { _settings.SortByState = _checks[7].Checked; Save(); });
            y += step;
            _checks[8] = AddCheck("启动时最小化到托盘", x, y, _settings.StartMinimized, delegate { _settings.StartMinimized = _checks[8].Checked; Save(); });
            y += step;
            _checks[9] = AddCheck("隐私模式（只显示状态，不显示对话名 / 内容）", x, y, _settings.PrivacyMode, delegate { _settings.PrivacyMode = _checks[9].Checked; Save(); });
            y += step;
            _checks[10] = AddCheck("跳转后把主窗口收进托盘", x, y, _settings.HideAfterJump, delegate { _settings.HideAfterJump = _checks[10].Checked; Save(); });
            y += Px(22);
            Label jumpHint = new Label();
            jumpHint.Text = "开启后：跳转成功后主窗口自动收进托盘，总览窗口不受影响。";
            jumpHint.AutoSize = true;
            jumpHint.Font = _fonts.F75;
            jumpHint.ForeColor = Ui.TextFaint;
            jumpHint.BackColor = Ui.Bg;
            jumpHint.Location = new Point(x + Px(22), y);
            _scroll.Controls.Add(jumpHint);
            y += Px(24);
            _checks[11] = AddCheck("自动检查更新", x, y, _settings.AutoCheckUpdate, delegate
            {
                _settings.AutoCheckUpdate = _checks[11].Checked;
                Save();
                if (_updateEvery != null) _updateEvery.Enabled = _checks[11].Checked;
            });

            _updateEvery = new ComboBox();
            _updateEvery.DropDownStyle = ComboBoxStyle.DropDownList;
            _updateEvery.FlatStyle = FlatStyle.Flat;
            _updateEvery.Font = _fonts.F75;
            _updateEvery.BackColor = Ui.Bg2;
            _updateEvery.ForeColor = Ui.Text;
            _updateEvery.Items.AddRange(new object[]
            {
                "每 1 小时", "每 3 小时", "每 6 小时", "每 12 小时", "每 24 小时"
            });
            int[] hours = new int[] { 1, 3, 6, 12, 24 };
            int sel = 2;
            for (int i = 0; i < hours.Length; i++)
                if (hours[i] == _settings.UpdateCheckHours) sel = i;
            _updateEvery.SelectedIndex = sel;
            _updateEvery.Location = new Point(x + Px(130), y - Px(2));
            _updateEvery.Width = Px(110);
            _updateEvery.Enabled = _settings.AutoCheckUpdate;
            _updateEvery.SelectedIndexChanged += delegate
            {
                int[] opts = new int[] { 1, 3, 6, 12, 24 };
                int i = _updateEvery.SelectedIndex;
                if (i < 0 || i >= opts.Length) return;
                _settings.UpdateCheckHours = opts[i];
                Save();
            };
            _scroll.Controls.Add(_updateEvery);
            y += step;

            Label scaleLabel = new Label();
            scaleLabel.Text = "界面缩放";
            scaleLabel.AutoSize = true;
            scaleLabel.Font = _fonts.F85;
            scaleLabel.ForeColor = Ui.Text;
            scaleLabel.BackColor = Ui.Bg;
            scaleLabel.Location = new Point(x, y + Px(2));
            _scroll.Controls.Add(scaleLabel);

            _uiScale = new ComboBox();
            _uiScale.DropDownStyle = ComboBoxStyle.DropDownList;
            _uiScale.FlatStyle = FlatStyle.Flat;
            _uiScale.Font = _fonts.F75;
            _uiScale.BackColor = Ui.Bg2;
            _uiScale.ForeColor = Ui.Text;
            _uiScale.Items.AddRange(new object[]
            {
                "自动（跟随系统）", "100%", "125%", "150%", "175%", "200%"
            });
            int[] percents = new int[] { 0, 100, 125, 150, 175, 200 };
            int psel = 0;
            for (int i = 0; i < percents.Length; i++)
                if (percents[i] == _settings.UiScalePercent) psel = i;
            _uiScale.SelectedIndex = psel;
            _uiScale.Location = new Point(x + Px(90), y - Px(2));
            _uiScale.Width = Px(130);
            _uiScale.SelectedIndexChanged += delegate
            {
                int[] opts = new int[] { 0, 100, 125, 150, 175, 200 };
                int i = _uiScale.SelectedIndex;
                if (i < 0 || i >= opts.Length) return;
                _settings.UiScalePercent = opts[i];
                Save();
                if (UiScaleChanged != null) UiScaleChanged();
            };
            _scroll.Controls.Add(_uiScale);
            y += step;
            }

            // ---- 版本 / 检查更新 ----
            if (_activePage == 2)
            {
            AddIntro("版本与自动更新、GitHub 项目主页、Claude 钩子", x, y);
            y += Px(26);
            Label ver = new Label();
            ver.Text = "当前版本 v" + AppInfo.Version;
            ver.AutoSize = true;
            ver.Font = _fonts.F85;
            ver.ForeColor = Ui.TextDim;
            ver.BackColor = Ui.Bg;
            ver.Location = new Point(x, y + Px(5));
            _scroll.Controls.Add(ver);

            _updateBtn = new Button();
            _updateBtn.Text = "检查更新";
            _updateBtn.Size = new Size(Px(96), Px(28));
            _updateBtn.Location = new Point(ClientSize.Width - Px(24) - _updateBtn.Width, y);
            _updateBtn.FlatStyle = FlatStyle.Flat;
            _updateBtn.FlatAppearance.BorderColor = Ui.Line;
            _updateBtn.BackColor = Ui.Bg3;
            _updateBtn.ForeColor = Ui.Text;
            _updateBtn.Click += delegate { CheckUpdates(); };
            _scroll.Controls.Add(_updateBtn);

            _updateStatus = new Label();
            _updateStatus.Text = "";
            _updateStatus.AutoSize = false;
            _updateStatus.Font = _fonts.F75;
            _updateStatus.ForeColor = Ui.TextFaint;
            _updateStatus.BackColor = Ui.Bg;
            _updateStatus.Location = new Point(x, y + Px(28));
            _updateStatus.Size = new Size(ClientSize.Width - Px(48), Px(18));
            _scroll.Controls.Add(_updateStatus);

            // ---- 项目主页 / 求 Star ----
            y += Px(44);
            Label repoLabel = new Label();
            repoLabel.Text = "GitHub：IDShallow/ai-traffic-light ↗";
            repoLabel.AutoSize = true;
            repoLabel.Font = _fonts.F85;
            repoLabel.ForeColor = Color.FromArgb(120, 170, 255);
            repoLabel.BackColor = Ui.Bg;
            repoLabel.Cursor = Cursors.Hand;
            repoLabel.Location = new Point(x, y);
            repoLabel.Click += delegate { OpenRepo(); };
            _scroll.Controls.Add(repoLabel);

            Label starHint = new Label();
            starHint.Text = "如果它帮到了你，点上面的链接给个 ⭐ Star 支持一下；有问题也欢迎提 Issue。";
            starHint.AutoSize = true;
            starHint.Font = _fonts.F75;
            starHint.ForeColor = Ui.TextFaint;
            starHint.BackColor = Ui.Bg;
            starHint.Location = new Point(x, y + Px(20));
            _scroll.Controls.Add(starHint);
            AddLink("查看完整使用说明与设置指南 ↗", AppInfo.RepoUrl + "#%E4%BD%BF%E7%94%A8", x, y + Px(42));

            // ---- 钩子 ----
            y += Px(68);
            Label hookTitle = new Label();
            hookTitle.Text = "精确状态（Claude 钩子）";
            hookTitle.ForeColor = Ui.Text;
            hookTitle.BackColor = Ui.Bg;
            hookTitle.Font = _fonts.F95B;
            hookTitle.AutoSize = true;
            hookTitle.Location = new Point(x, y);
            _scroll.Controls.Add(hookTitle);
            y += Px(26);

            _hookStatus = new Label();
            _hookStatus.AutoSize = true;
            _hookStatus.Font = _fonts.F8;
            _hookStatus.Location = new Point(x, y);
            _scroll.Controls.Add(_hookStatus);

            _hookBtn = new Button();
            _hookBtn.Text = "安装钩子";
            _hookBtn.Size = new Size(Px(96), Px(28));
            _hookBtn.Location = new Point(ClientSize.Width - Px(24) - _hookBtn.Width, y - Px(6));
            _hookBtn.FlatStyle = FlatStyle.Flat;
            _hookBtn.FlatAppearance.BorderColor = Ui.Line;
            _hookBtn.BackColor = Ui.Bg3;
            _hookBtn.ForeColor = Ui.Text;
            _hookBtn.Click += delegate { ToggleHooks(); };
            _scroll.Controls.Add(_hookBtn);

            y += Px(30);
            Label hint = new Label();
            hint.Text = "钩子写进 ~/.claude/settings.json（先备份、只增不改），\n用来精确捕捉“需要你回答 / 刚做完 / 出错”的时刻。\n不装也能用：靠会话注册表判断忙/闲，只是精度稍差。\n已开着的会话要重开一次才会带上钩子。";
            hint.AutoSize = true;
            hint.Font = _fonts.F75;
            hint.ForeColor = Ui.TextFaint;
            hint.BackColor = Ui.Bg;
            hint.Location = new Point(x, y);
            _scroll.Controls.Add(hint);
            y += Px(84);
            }

            // ---- 监控来源 ----
            if (_activePage == 3)
            {
            AddIntro("选择要监控的来源与会话；取消勾选的会话不显示也不提醒", x, y);
            y += Px(26);
            Label sources = new Label();
            sources.Text = "监控来源";
            sources.AutoSize = true;
            sources.Font = _fonts.F75;
            sources.ForeColor = Ui.TextFaint;
            sources.BackColor = Ui.Bg;
            sources.Location = new Point(x, y);
            _scroll.Controls.Add(sources);

            Button pick = new Button();
            pick.Text = "选择监控的对话…";
            pick.Size = new Size(Px(150), Px(24));
            pick.Location = new Point(ClientSize.Width - Px(24) - pick.Width, y - Px(4));
            pick.FlatStyle = FlatStyle.Flat;
            pick.FlatAppearance.BorderColor = Ui.Line;
            pick.BackColor = Ui.Bg3;
            pick.ForeColor = Ui.Text;
            pick.Click += delegate { PickSessions(); };
            _scroll.Controls.Add(pick);
            y += Px(24);

            _checks[12] = AddCheck("Claude Code", x, y, _settings.MonitorClaude,
                delegate { _settings.MonitorClaude = _checks[12].Checked; Save(); });
            _checks[13] = AddCheck("Codex", x + Px(106), y, _settings.MonitorCodex,
                delegate { _settings.MonitorCodex = _checks[13].Checked; Save(); });
            _checks[14] = AddCheck("DeepSeek Harness", x + Px(186), y, _settings.MonitorDsh,
                delegate { _settings.MonitorDsh = _checks[14].Checked; Save(); });
            y += Px(34);
            }

            // ---- 外部通知（Qmsg 推荐 / 飞书 / SMTP）----
            if (_activePage == 1)
            {
            AddIntro("不在电脑边时把状态变化推送到手机；推荐 Qmsg 酱（QQ）", x, y);
            y += Px(24);
            _checks[15] = AddCheck("外部推送（离开电脑也能收到提醒）", x, y, _settings.ExternalNotify,
                delegate { _settings.ExternalNotify = _checks[15].Checked; Save(); });
            y += Px(28);

            _checks[19] = AddCheck("暂离模式（手动标记不在电脑边）", x, y, _settings.AwayMode,
                delegate { _settings.AwayMode = _checks[19].Checked; Save(); });
            y += Px(28);

            _checks[20] = AddCheck("锁屏/休眠/屏保时自动推送（即使总开关关闭）", x, y, _settings.PushOnLocked,
                delegate { _settings.PushOnLocked = _checks[20].Checked; Save(); });
            y += Px(28);

            _checks[21] = AddCheck("通知底部显示电脑名（隐私模式下自动隐藏）", x, y, _settings.ShowHostInNotify,
                delegate { _settings.ShowHostInNotify = _checks[21].Checked; Save(); });
            y += Px(28);

            AddHint("在电脑边只弹本机气泡；暂离/锁屏/休眠/屏保时按优先级发外部", x + Px(22), y);
            y += Px(24);

            Label priLabel = new Label();
            priLabel.Text = "渠道优先级（推荐 Qmsg 在前；从上到下依次尝试，成功即停）";
            priLabel.AutoSize = true;
            priLabel.Font = _fonts.F85;
            priLabel.ForeColor = Ui.Text;
            priLabel.BackColor = Ui.Bg;
            priLabel.Location = new Point(x, y);
            _scroll.Controls.Add(priLabel);
            y += Px(24);

            ListBox priList = new ListBox();
            priList.Font = _fonts.F75;
            priList.BackColor = Ui.Bg2;
            priList.ForeColor = Ui.Text;
            priList.BorderStyle = BorderStyle.FixedSingle;
            priList.IntegralHeight = false;
            priList.Location = new Point(x, y);
            priList.Size = new Size(Px(250), Px(64));
            _scroll.Controls.Add(priList);
            RefreshPriorityList(priList, 0);

            Button priUp = AddInlineButton("上移", x + Px(260), y, Px(72), Px(26));
            priUp.Click += delegate
            {
                int i = priList.SelectedIndex;
                if (i <= 0) return;
                SwapChannel(i, i - 1);
                RefreshPriorityList(priList, i - 1);
            };
            Button priDown = AddInlineButton("下移", x + Px(260), y + Px(30), Px(72), Px(26));
            priDown.Click += delegate
            {
                int i = priList.SelectedIndex;
                string[] order = AppSettings.NormalizeChannelOrder(_settings.ChannelOrder);
                if (i < 0 || i >= order.Length - 1) return;
                SwapChannel(i, i + 1);
                RefreshPriorityList(priList, i + 1);
            };
            y += Px(68);

            Label levelLabel = new Label();
            levelLabel.Text = "内容级别";
            levelLabel.AutoSize = true;
            levelLabel.Font = _fonts.F85;
            levelLabel.ForeColor = Ui.Text;
            levelLabel.BackColor = Ui.Bg;
            levelLabel.Location = new Point(x, y + Px(3));
            _scroll.Controls.Add(levelLabel);

            ComboBox levelCombo = new ComboBox();
            levelCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            levelCombo.FlatStyle = FlatStyle.Flat;
            levelCombo.Font = _fonts.F75;
            levelCombo.BackColor = Ui.Bg2;
            levelCombo.ForeColor = Ui.Text;
            levelCombo.Items.AddRange(new object[]
            {
                "仅状态", "标准（+标题·项目）", "详细（+摘要）", "完整（+问题与选项）"
            });
            int lv = _settings.ExternalDetail;
            if (lv < 1 || lv > 4) lv = 2;
            levelCombo.SelectedIndex = lv - 1;
            levelCombo.Location = new Point(x + Px(72), y - Px(2));
            levelCombo.Width = Px(170);
            levelCombo.SelectedIndexChanged += delegate
            {
                int i = levelCombo.SelectedIndex;
                if (i < 0 || i >= 4) return;
                _settings.ExternalDetail = i + 1;
                Save();
            };
            _scroll.Controls.Add(levelCombo);
            y += Px(28);

            AddHint("开启隐私模式时，外发内容强制只发送「仅状态」", x + Px(22), y);
            y += Px(22);

            // Qmsg 酱（QQ，推荐）
            _checks[17] = AddCheck("Qmsg 酱（QQ·推荐）", x, y, _settings.QmsgEnabled,
                delegate { _settings.QmsgEnabled = _checks[17].Checked; Save(); });
            Button qmTest = AddSmallButton("发送测试", y - Px(3));
            qmTest.Click += delegate { StartChannelTest("qmsg", qmTest, _qmsgStatus); };
            y += Px(30);

            AddFieldLabel("Key", x, y + Px(3));
            TextBox qmKey = AddTextBox(_settings.QmsgKey, x + Px(72), y,
                ClientSize.Width - Px(24) - (x + Px(72)), true);
            qmKey.TextChanged += delegate { _settings.QmsgKey = qmKey.Text.Trim(); Save(); };
            y += Px(28);
            AddLink("打开 qmsg.zendee.cn 用 QQ 登录获取 Key ↗", "https://qmsg.zendee.cn/", x + Px(72), y);
            y += Px(20);
            AddHint("① 用 QQ 登录后复制 Key；② QQ 扫码加机器人并把 Key 发给它完成绑定", x + Px(22), y);
            y += Px(20);
            AddHint("③ 点发送测试；每日 500 条、同一 Key 3 秒 1 条；链接/IP/长数字自动过滤", x + Px(22), y);
            y += Px(22);
            _qmsgStatus = AddStatusLabel(x, y);
            y += Px(30);

            // 飞书
            _checks[16] = AddCheck("飞书群机器人（需建群）", x, y, _settings.FeishuEnabled,
                delegate { _settings.FeishuEnabled = _checks[16].Checked; Save(); });
            Button fsTest = AddSmallButton("发送测试", y - Px(3));
            fsTest.Click += delegate { StartChannelTest("feishu", fsTest, _feishuStatus); };
            y += Px(30);
            AddHint("群设置 → 添加自定义机器人 → 复制 Webhook；建议开「签名校验」", x + Px(22), y);
            y += Px(22);

            AddFieldLabel("Webhook", x, y + Px(3));
            TextBox fsWebhook = AddTextBox(_settings.FeishuWebhook, x + Px(72), y,
                ClientSize.Width - Px(24) - (x + Px(72)), false);
            fsWebhook.TextChanged += delegate { _settings.FeishuWebhook = fsWebhook.Text.Trim(); Save(); };
            y += Px(28);

            AddFieldLabel("签名密钥", x, y + Px(3));
            TextBox fsSecret = AddTextBox(_settings.FeishuSecret, x + Px(72), y,
                ClientSize.Width - Px(24) - (x + Px(72)), true);
            fsSecret.TextChanged += delegate { _settings.FeishuSecret = fsSecret.Text.Trim(); Save(); };
            y += Px(28);
            AddHint("密钥可留空；飞书机器人安全设置建议用签名校验", x + Px(72), y);
            y += Px(22);
            _feishuStatus = AddStatusLabel(x, y);
            y += Px(30);

            // SMTP
            _checks[18] = AddCheck("SMTP 邮件", x, y, _settings.SmtpEnabled,
                delegate { _settings.SmtpEnabled = _checks[18].Checked; Save(); });
            Button smtpTest = AddSmallButton("发送测试", y - Px(3));
            smtpTest.Click += delegate { StartChannelTest("smtp", smtpTest, _smtpStatus); };
            y += Px(30);

            int sx = x + Px(80);
            string[] presetKeys = new string[] { "custom", "qq", "163", "126", "gmail", "outlook" };
            AddFieldLabel("邮箱类型", x, y + Px(3));
            ComboBox smtpPreset = new ComboBox();
            smtpPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            smtpPreset.FlatStyle = FlatStyle.Flat;
            smtpPreset.Font = _fonts.F75;
            smtpPreset.BackColor = Ui.Bg2;
            smtpPreset.ForeColor = Ui.Text;
            smtpPreset.Items.AddRange(new object[]
            {
                "自定义", "QQ邮箱", "163邮箱", "126邮箱", "Gmail", "Outlook"
            });
            string curPreset = AppSettings.NormalizeSmtpPreset(_settings.SmtpPreset);
            int presetIdx = 0;
            for (int i = 0; i < presetKeys.Length; i++)
                if (presetKeys[i] == curPreset) presetIdx = i;
            smtpPreset.SelectedIndex = presetIdx;
            smtpPreset.Location = new Point(sx, y - Px(2));
            smtpPreset.Width = Px(160);
            _scroll.Controls.Add(smtpPreset);
            y += Px(28);

            AddFieldLabel("服务器", x, y + Px(3));
            TextBox smtpH = AddTextBox(_settings.SmtpHost, sx, y, Px(186), false);
            smtpH.TextChanged += delegate { _settings.SmtpHost = smtpH.Text.Trim(); Save(); };
            AddFieldLabel("端口", sx + Px(196), y + Px(3));
            TextBox smtpPort = AddTextBox(_settings.SmtpPort.ToString(), sx + Px(230), y, Px(58), false);
            smtpPort.TextChanged += delegate
            {
                int p;
                if (int.TryParse(smtpPort.Text.Trim(), out p) && p >= 1 && p <= 65535)
                {
                    _settings.SmtpPort = p;
                    Save();
                }
            };
            bool presetFixed = curPreset != "custom";
            smtpH.Enabled = !presetFixed;
            smtpPort.Enabled = !presetFixed;
            smtpPreset.SelectedIndexChanged += delegate
            {
                int i = smtpPreset.SelectedIndex;
                if (i < 0 || i >= presetKeys.Length) return;
                _settings.SmtpPreset = presetKeys[i];
                if (presetKeys[i] != "custom")
                {
                    string h;
                    int p;
                    AppSettings.SmtpPresetHostPort(presetKeys[i], out h, out p);
                    _settings.SmtpHost = h;
                    _settings.SmtpPort = p;
                    smtpH.Text = h;
                    smtpPort.Text = p.ToString();
                }
                bool fixedHost = presetKeys[i] != "custom";
                smtpH.Enabled = !fixedHost;
                smtpPort.Enabled = !fixedHost;
                Save();
            };
            y += Px(28);

            int sw = ClientSize.Width - Px(24) - sx;
            AddFieldLabel("账号", x, y + Px(3));
            TextBox smtpUser = AddTextBox(_settings.SmtpUser, sx, y, sw, false);
            smtpUser.TextChanged += delegate { _settings.SmtpUser = smtpUser.Text.Trim(); Save(); };
            y += Px(28);

            AddFieldLabel("密码/授权码", x, y + Px(3));
            TextBox smtpPass = AddTextBox(_settings.SmtpPass, sx, y, sw, true);
            smtpPass.TextChanged += delegate { _settings.SmtpPass = smtpPass.Text.Trim(); Save(); };
            y += Px(28);

            AddFieldLabel("发件人(可空)", x, y + Px(3));
            TextBox smtpFrom = AddTextBox(_settings.SmtpFrom, sx, y, sw, false);
            smtpFrom.TextChanged += delegate { _settings.SmtpFrom = smtpFrom.Text.Trim(); Save(); };
            y += Px(28);

            AddFieldLabel("收件人", x, y + Px(3));
            TextBox smtpTo = AddTextBox(_settings.SmtpTo, sx, y, sw, false);
            smtpTo.TextChanged += delegate { _settings.SmtpTo = smtpTo.Text.Trim(); Save(); };
            y += Px(28);

            AddHint("邮箱预设自动填服务器/端口；QQ/163/126 填授权码；465=SSL / 587=STARTTLS", x + Px(22), y);
            y += Px(22);
            _smtpStatus = AddStatusLabel(x, y);
            y += Px(34);

            // 通知模板
            AddFieldLabel("通知模板", x, y + Px(3));
            Button tplReset = AddSmallButton("恢复默认", y - Px(3));
            y += Px(30);

            TextBox tplBox = new TextBox();
            tplBox.Multiline = true;
            tplBox.AcceptsReturn = true;
            tplBox.WordWrap = false;
            tplBox.ScrollBars = ScrollBars.Vertical;
            tplBox.Font = _fonts.F75;
            tplBox.BackColor = Ui.Bg2;
            tplBox.ForeColor = Ui.Text;
            tplBox.BorderStyle = BorderStyle.FixedSingle;
            tplBox.Location = new Point(x, y);
            tplBox.Size = new Size(ClientSize.Width - Px(48), Px(156));
            tplBox.Text = (string.IsNullOrEmpty(_settings.NotifyTemplate)
                ? PushMessageBuilder.DefaultTemplate : _settings.NotifyTemplate)
                .Replace("\r\n", "\n").Replace("\n", "\r\n");
            tplBox.TextChanged += delegate
            {
                if (_resettingTemplate) return;
                _settings.NotifyTemplate = tplBox.Text;
                Save();
            };
            _scroll.Controls.Add(tplBox);
            y += Px(164);

            tplReset.Click += delegate
            {
                _resettingTemplate = true;
                _settings.NotifyTemplate = "";
                Save();
                tplBox.Text = PushMessageBuilder.DefaultTemplate.Replace("\n", "\r\n");
                _resettingTemplate = false;
            };

            AddWrappedHint(
                "占位符：{emoji} {status} {provider} {title} {project} {summary} {question} {options} {lastPrompt} {time} {host} {sessionId}\n" +
                "组合块：{headline} {metaLine} {summaryLine} {questionLine} {optionsLines} {lastPromptLine} {allStatusBlock} {footerLine}\n" +
                "占位符为空时整行自动省略；{allStatusBlock} 仅在「仅状态」级别显示所有对话当前状态；清空模板并用「恢复默认」可还原内置模板。",
                x, y, ClientSize.Width - Px(48), Px(112));
            y += Px(118);
            }

            // 底部按钮跟随内容高度（内容超过一屏时由滚动面板兜住）
            int footerY = y;
            Button openDir = new Button();
            openDir.Text = "打开配置目录";
            openDir.Size = new Size(Px(110), Px(30));
            openDir.Location = new Point(x, footerY);
            openDir.FlatStyle = FlatStyle.Flat;
            openDir.FlatAppearance.BorderColor = Ui.Line;
            openDir.BackColor = Ui.Bg3;
            openDir.ForeColor = Ui.Text;
            openDir.Click += delegate
            {
                try
                {
                    Directory.CreateDirectory(Paths.AppData);
                    Process.Start("explorer.exe", "\"" + Paths.AppData + "\"");
                }
                catch { }
            };
            _scroll.Controls.Add(openDir);

            Button exportBtn = AddInlineButton("导出配置…", x + Px(118), footerY, Px(86), Px(30));
            exportBtn.Click += delegate { ExportConfig(); };
            Button importBtn = AddInlineButton("导入配置…", x + Px(212), footerY, Px(86), Px(30));
            importBtn.Click += delegate { ImportConfig(); };

            Button close = new Button();
            close.Text = "关闭";
            close.Size = new Size(Px(86), Px(30));
            close.Location = new Point(ClientSize.Width - Px(24) - close.Width, footerY);
            close.FlatStyle = FlatStyle.Flat;
            close.FlatAppearance.BorderColor = Ui.Line;
            close.BackColor = Ui.Bg3;
            close.ForeColor = Ui.Text;
            close.Click += delegate { Close(); };
            _scroll.Controls.Add(close);

            _scroll.AutoScrollMinSize = new Size(0, footerY + Px(30) + Px(20));
            if (_restoreScrollY >= 0)
            {
                int sy = _restoreScrollY;
                _restoreScrollY = -1;
                try { _scroll.AutoScrollPosition = new Point(0, sy); } catch { }
            }

            UpdateHookStatus();
            ApplyPendingUpdate();
        }

        private static string ChannelDisplayName(string key)
        {
            if (key == "feishu") return "飞书群机器人";
            if (key == "qmsg") return "Qmsg 酱（QQ）";
            if (key == "smtp") return "SMTP 邮件";
            return key;
        }

        private static readonly string[] PageTitles = new string[]
        {
            "常规", "外部通知", "更新·钩子", "监控来源"
        };

        private void BuildTabs(int top, int height)
        {
            int x0 = Px(24);
            int gap = Px(6);
            int total = ClientSize.Width - Px(48);
            int w = (total - gap * 3) / 4;
            for (int i = 0; i < PageTitles.Length; i++)
            {
                Button b = new Button();
                bool active = i == _activePage;
                b.Text = PageTitles[i];
                b.Font = _fonts.F85;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = active ? Ui.TextDim : Ui.Line;
                b.BackColor = active ? Ui.Bg3 : Ui.Bg2;
                b.ForeColor = active ? Ui.Text : Ui.TextDim;
                b.Location = new Point(x0 + i * (w + gap), top + Px(7));
                b.Size = new Size(w, height - Px(12));
                b.Cursor = Cursors.Hand;
                int page = i;
                b.Click += delegate { SwitchPage(page); };
                Controls.Add(b);
            }
        }

        private void SwitchPage(int page)
        {
            if (page == _activePage) return;
            _activePage = page;
            _restoreScrollY = 0;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed) Rebuild();
                });
            }
            catch { }
        }

        private void AddIntro(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = _fonts.F8;
            l.ForeColor = Ui.TextDim;
            l.BackColor = Ui.Bg;
            l.Location = new Point(x, y);
            _scroll.Controls.Add(l);
        }

        private Label AddLink(string text, string url, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = _fonts.F75;
            l.ForeColor = Color.FromArgb(120, 170, 255);
            l.BackColor = Ui.Bg;
            l.Cursor = Cursors.Hand;
            l.Location = new Point(x, y);
            l.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch { }
            };
            _scroll.Controls.Add(l);
            return l;
        }

        private void AddWrappedHint(string text, int x, int y, int width, int height)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Font = _fonts.F75;
            l.ForeColor = Ui.TextFaint;
            l.BackColor = Ui.Bg;
            l.Location = new Point(x, y);
            l.Size = new Size(width, height);
            _scroll.Controls.Add(l);
        }

        private void RefreshPriorityList(ListBox list, int selected)
        {
            if (list == null) return;
            string[] order = AppSettings.NormalizeChannelOrder(_settings.ChannelOrder);
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < order.Length; i++)
                list.Items.Add((i + 1) + ". " + ChannelDisplayName(order[i]));
            if (selected < 0) selected = 0;
            if (selected >= list.Items.Count) selected = list.Items.Count - 1;
            list.SelectedIndex = selected;
            list.EndUpdate();
        }

        private void SwapChannel(int a, int b)
        {
            string[] order = AppSettings.NormalizeChannelOrder(_settings.ChannelOrder);
            if (a < 0 || b < 0 || a >= order.Length || b >= order.Length) return;
            string t = order[a];
            order[a] = order[b];
            order[b] = t;
            _settings.ChannelOrder = order;
            Save();
        }

        private void ExportConfig()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "导出配置";
                dlg.Filter = "JSON 配置文件 (*.json)|*.json|所有文件 (*.*)|*.*";
                dlg.FileName = "ai-traffic-light-config.json";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                DialogResult warn = MessageBox.Show(this,
                    "导出的配置文件包含推送 Token / Webhook / 签名密钥 / SMTP 授权码（明文），\n请妥善保管，不要发给不可信的人。\n\n继续导出吗？",
                    "导出配置", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (warn != DialogResult.Yes) return;

                try
                {
                    File.WriteAllText(dlg.FileName, ConfigIO.ExportText(_settings), new System.Text.UTF8Encoding(false));
                    MessageBox.Show(this, "配置已导出：\n" + dlg.FileName, "导出成功",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "导出失败：" + ex.Message, "导出配置",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ImportConfig()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "导入配置";
                dlg.Filter = "JSON 配置文件 (*.json)|*.json|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string text;
                try { text = File.ReadAllText(dlg.FileName); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "读取失败：" + ex.Message, "导入配置",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string err;
                AppSettings imported = ConfigIO.Parse(text, out err);
                if (imported == null)
                {
                    MessageBox.Show(this, "导入失败：" + err, "导入配置",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                DialogResult ok = MessageBox.Show(this,
                    "将用配置文件覆盖当前设置（包括通知渠道、密钥、已监控会话选择等），\n窗口位置等本机状态会保留。\n\n继续导入吗？",
                    "导入配置", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ok != DialogResult.Yes) return;

                string backup = ConfigIO.BackupCurrent();
                _settings.CopyPortableFrom(imported);
                _settings.Save();
                _restoreScrollY = -1;

                string msg = "配置已导入并生效。";
                if (!string.IsNullOrEmpty(backup)) msg += "\n原配置已备份到：\n" + backup;
                MessageBox.Show(this, msg, "导入成功", MessageBoxButtons.OK, MessageBoxIcon.Information);

                // 事件处理返回后再重建界面，避免在当前按钮的点击回调里销毁自身
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (!IsDisposed) Rebuild();
                    });
                }
                catch { }
            }
        }

        private Label AddFieldLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = _fonts.F85;
            l.ForeColor = Ui.Text;
            l.BackColor = Ui.Bg;
            l.Location = new Point(x, y);
            _scroll.Controls.Add(l);
            return l;
        }

        private void AddHint(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = _fonts.F75;
            l.ForeColor = Ui.TextFaint;
            l.BackColor = Ui.Bg;
            l.Location = new Point(x, y);
            _scroll.Controls.Add(l);
        }

        private TextBox AddTextBox(string value, int x, int y, int width, bool password)
        {
            TextBox tb = new TextBox();
            tb.Text = value ?? "";
            tb.Font = _fonts.F85;
            tb.BackColor = Ui.Bg2;
            tb.ForeColor = Ui.Text;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Location = new Point(x, y);
            tb.Width = Math.Max(Px(40), width);
            if (password) tb.UseSystemPasswordChar = true;
            _scroll.Controls.Add(tb);
            return tb;
        }

        private Button AddSmallButton(string text, int y)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(Px(86), Px(26));
            b.Location = new Point(ClientSize.Width - Px(24) - b.Width, y);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Ui.Line;
            b.BackColor = Ui.Bg3;
            b.ForeColor = Ui.Text;
            _scroll.Controls.Add(b);
            return b;
        }

        private Button AddInlineButton(string text, int x, int y, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(w, h);
            b.Location = new Point(x, y);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Ui.Line;
            b.BackColor = Ui.Bg3;
            b.ForeColor = Ui.Text;
            _scroll.Controls.Add(b);
            return b;
        }

        private Label AddStatusLabel(int x, int y)
        {
            Label l = new Label();
            l.Text = "";
            l.AutoSize = false;
            l.Font = _fonts.F75;
            l.ForeColor = Ui.TextFaint;
            l.BackColor = Ui.Bg;
            l.Location = new Point(x, y);
            l.Size = new Size(ClientSize.Width - Px(48), Px(30));
            _scroll.Controls.Add(l);
            return l;
        }

        private void StartChannelTest(string channel, Button button, Label status)
        {
            if (button != null) button.Enabled = false;
            if (status != null)
            {
                status.ForeColor = Ui.TextDim;
                status.Text = "正在发送测试…";
            }

            Thread t = new Thread(delegate()
            {
                string err = "";
                try { err = PushChannels.SendTest(channel, _settings); }
                catch (Exception ex) { err = ex.GetType().Name; }
                if (IsDisposed) return;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (IsDisposed) return;
                        if (button != null && !button.IsDisposed) button.Enabled = true;
                        if (status != null && !status.IsDisposed)
                        {
                            if (string.IsNullOrEmpty(err))
                            {
                                status.ForeColor = Ui.Green;
                                status.Text = "测试发送成功，请查看接收渠道";
                            }
                            else
                            {
                                status.ForeColor = Ui.Red;
                                status.Text = "测试失败：" + err;
                            }
                        }
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void ApplyPendingUpdate()
        {
            if (_pending == null || _updateStatus == null) return;
            _updateStatus.ForeColor = Ui.Amber;
            _updateStatus.Text = "发现新版本 v" + _pending.Version + "，点「检查更新」安装";
        }

        /// <summary>后台检查完成时由主窗口调用。</summary>
        public void SetPendingUpdate(UpdateInfo info)
        {
            _pending = info;
            ApplyPendingUpdate();
        }

        private void PickSessions()
        {
            using (SessionsForm f = new SessionsForm(_settings, _sessions, _nameProvider, _scale))
            {
                f.ShowDialog(this);
            }
        }

        private void OpenRepo()
        {
            try
            {
                Process.Start(new ProcessStartInfo(AppInfo.RepoUrl) { UseShellExecute = true });
            }
            catch { }
        }

        private CheckBox AddCheck(string text, int x, int y, bool value, EventHandler changed)
        {
            CheckBox cb = new CheckBox();
            cb.Text = text;
            cb.AutoSize = true;
            cb.Font = _fonts.F85;
            cb.ForeColor = Ui.Text;
            cb.BackColor = Ui.Bg;
            cb.FlatStyle = FlatStyle.Flat;
            cb.Location = new Point(x, y);
            cb.Checked = value;
            cb.CheckedChanged += changed;
            _scroll.Controls.Add(cb);
            return cb;
        }

        private void Save()
        {
            _settings.Save();
        }

        // ---------- 钩子 ----------

        private void ToggleHooks()
        {
            string error;
            bool installed = HooksSetup.IsInstalled();

            if (!installed)
            {
                if (HooksSetup.Install(out error))
                {
                    _settings.HooksEnabled = true;
                    _settings.Save();
                    MessageBox.Show(this, "钩子已安装。\n\n已开着的会话要重开一次才会生效。", "完成",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this, error, "安装失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else
            {
                if (HooksSetup.Uninstall(out error))
                {
                    _settings.HooksEnabled = false;
                    _settings.Save();
                    MessageBox.Show(this, "钩子已卸载。", "完成",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this, error, "卸载失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            UpdateHookStatus();
        }

        private void UpdateHookStatus()
        {
            bool installed = HooksSetup.IsInstalled();
            if (_hookStatus != null)
            {
                _hookStatus.Text = installed ? "状态：已安装" : "状态：未安装";
                _hookStatus.ForeColor = installed ? Ui.Green : Ui.TextDim;
            }
            if (_hookBtn != null) _hookBtn.Text = installed ? "卸载钩子" : "安装钩子";
        }

        // ---------- 更新 ----------

        private void CheckUpdates()
        {
            if (_updateBtn != null) _updateBtn.Enabled = false;
            if (_updateStatus != null)
            {
                _updateStatus.ForeColor = Ui.TextDim;
                _updateStatus.Text = "正在检查更新…";
            }

            Thread t = new Thread(delegate()
            {
                try
                {
                    UpdateInfo info = UpdateChecker.Check();
                    if (IsDisposed) return;
                    BeginInvoke((MethodInvoker)delegate { OnUpdateChecked(info); });
                }
                catch (Exception ex)
                {
                    if (IsDisposed) return;
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (_updateBtn != null && !_updateBtn.IsDisposed) _updateBtn.Enabled = true;
                            if (_updateStatus != null && !_updateStatus.IsDisposed)
                            {
                                _updateStatus.ForeColor = Ui.Red;
                                _updateStatus.Text = Ui.Shorten(ex.Message, 80);
                            }
                        });
                    }
                    catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void OnUpdateChecked(UpdateInfo info)
        {
            if (_updateBtn != null && !_updateBtn.IsDisposed) _updateBtn.Enabled = true;

            if (info == null)
            {
                if (_updateStatus != null && !_updateStatus.IsDisposed)
                {
                    _updateStatus.ForeColor = Ui.Green;
                    _updateStatus.Text = "已是最新版本（v" + AppInfo.Version + "）";
                }
                return;
            }

            if (_updateStatus != null && !_updateStatus.IsDisposed)
            {
                _updateStatus.ForeColor = Ui.Amber;
                _updateStatus.Text = "发现新版本 v" + info.Version;
            }
            if (UpdateFound != null) UpdateFound(info);

            string notes = string.IsNullOrEmpty(info.Notes) ? "" : "\n\n" + info.Notes;
            DialogResult r = MessageBox.Show(this,
                "发现新版本 v" + info.Version + "（当前 v" + AppInfo.Version + "）" + notes +
                "\n\n现在下载并安装吗？安装会覆盖当前程序，设置和监控数据都会保留。",
                "检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if (r != DialogResult.Yes) return;

            using (UpdateForm f = new UpdateForm(info))
            {
                f.ShowDialog(this);
            }
        }

        // ---------- 绘制 ----------

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _btnClose = new Rectangle(Width - Px(34), Px(8), Px(24), Px(24));
            try
            {
                using (GraphicsPath p = Ui.RoundPath(new Rectangle(0, 0, Width, Height), Px(10)))
                    Region = new Region(p);
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Ui.Bg))
                g.FillRectangle(b, ClientRectangle);

            TextRenderer.DrawText(g, "设置", _fonts.F12B,
                new Rectangle(Px(24), Px(12), Width - Px(80), Px(24)),
                Ui.Text, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            TextRenderer.DrawText(g, "×", _fonts.F10B, _btnClose,
                _hotClose ? Ui.Text : Ui.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            using (Pen p = new Pen(Color.FromArgb(255, 40, 45, 55), 1f))
                g.DrawLine(p, 0, HeaderH - 1, Width, HeaderH - 1);

            using (GraphicsPath path = Ui.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), Px(10)))
            using (Pen p = new Pen(Color.FromArgb(255, 46, 51, 62), 1f))
                g.DrawPath(p, path);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = _btnClose.Contains(e.Location);
            if (hot != _hotClose)
            {
                _hotClose = hot;
                Cursor = hot ? Cursors.Hand : Cursors.Default;
                Invalidate(new Rectangle(0, 0, Width, HeaderH));
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (_btnClose.Contains(e.Location)) { Close(); return; }
            if (e.Y < HeaderH)
            {
                try
                {
                    Win32.ReleaseCapture();
                    Win32.SendMessage(Handle, Win32.WM_NCLBUTTONDOWN, new IntPtr(Win32.HTCAPTION), IntPtr.Zero);
                }
                catch { }
            }
        }
    }
}
