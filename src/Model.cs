using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ClaudeTrafficLight
{
    internal enum SessState
    {
        Offline = 0,
        Working = 1,
        NeedsInput = 2,
        Done = 3,
        Error = 4
    }

    internal sealed class SessionInfo
    {
        public string Provider = "claude";   // claude | codex | dsh
        public string SessionId = "";
        public int Pid;
        public string Cwd = "";
        public string Name = "";
        public string HostSessionId = "";
        public string Title = "";
        public string ProjectName = "";
        public string Entrypoint = "";
        public string Kind = "";
        public string StatusRaw = "";
        public string WaitingFor = "";
        public DateTime StatusAt = DateTime.MinValue;

        public bool Alive;
        public SessState State = SessState.Offline;
        public bool Unread;
        /// <summary>用户取消勾选的会话：仍然显示状态，但不计数、不提示、不进总览。</summary>
        public bool Muted;
        public DateTime StateSince = DateTime.MinValue;

        public string LastPrompt = "";
        public string LastAssistant = "";
        public string LastTool = "";
        public string Model = "";
        public string ErrorText = "";
        public string PendingQuestion = "";
        public string PendingHeader = "";
        public string[] PendingOptions = new string[0];
        public int TodoDone;
        public int TodoTotal;
        public DateTime LastActivity = DateTime.MinValue;
        /// <summary>DSH：最后一次提问的时间（界面上的「N天」用的就是它，文件 mtime 不可靠）。</summary>
        public DateTime LastPromptAt = DateTime.MinValue;
        public DateTime FirstSeen = DateTime.MinValue;

        public string TranscriptPath = "";
        public string HookEvent = "";
        public string HookMessage = "";
        public DateTime HookAt = DateTime.MinValue;

        public string DisplayTitle()
        {
            // AI 标题优先；没有标题时才用会话名，并且排除 "administrator-e7" 这类派生名
            if (!string.IsNullOrEmpty(Title)) return Title;
            if (!string.IsNullOrEmpty(Name) && !IsDerivedSessionName(Name)) return Name;

            string p;
            if (Provider == "codex") p = "Codex";
            else if (Provider == "dsh") p = "DSH";
            else
            {
                p = ProjectName;
                if (string.IsNullOrEmpty(p)) p = "Claude";
            }

            if (SessionId.Length >= 8) return p + " · " + SessionId.Substring(0, 8);
            return p;
        }

        /// <summary>会话注册表里的 name 可能是 "&lt;机器名/用户名&gt;-两位十六进制"，不是给人看的标题。</summary>
        private static bool IsDerivedSessionName(string n)
        {
            string[] prefixes = new string[] { Environment.MachineName, Environment.UserName };
            for (int i = 0; i < prefixes.Length; i++)
            {
                string p = prefixes[i];
                if (string.IsNullOrEmpty(p)) continue;
                if (n.Length == p.Length + 3 &&
                    n.StartsWith(p + "-", StringComparison.OrdinalIgnoreCase) &&
                    IsHex(n[n.Length - 2]) && IsHex(n[n.Length - 1]))
                    return true;
            }
            return false;
        }

        private static bool IsHex(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        public string StateText()
        {
            switch (State)
            {
                case SessState.Working: return "工作中";
                case SessState.NeedsInput: return "等待你回答";
                case SessState.Done: return Unread ? "已完成（未读）" : "已完成";
                case SessState.Error: return "出错";
                default: return "已结束";
            }
        }
    }

    internal sealed class AppSettings
    {
        public int[] MainPos;
        public int[] MainSize;
        /// <summary>保存 MainSize 时窗口所在显示器的 DPI；跨屏恢复时按比例换算尺寸。</summary>
        public int MainDpi = 96;
        public int[] OverviewPos;
        public bool TopMost = true;
        public bool OverviewVisible;
        public bool Notify = true;
        public bool Sound = true;
        public bool NotifyNeeds = true;
        public bool NotifyDone = true;
        public bool NotifyError = true;
        public bool AutoStart;
        public bool ShowOffline;
        public bool SortByState = true;
        public bool HooksEnabled;
        public bool PrivacyMode;
        public bool MonitorClaude = true;
        public bool MonitorCodex = true;
        public bool MonitorDsh = true;
        /// <summary>跳转到对话后把主窗口收进托盘（总览窗口不受影响）。默认开启。</summary>
        public bool HideAfterJump = true;
        /// <summary>是否已经提示过“跳转后收进托盘”的说明（只提示一次）。</summary>
        public bool JumpHideHintShown;
        /// <summary>启动时/定期自动检查更新。</summary>
        public bool AutoCheckUpdate = true;
        /// <summary>自动检查间隔（小时）：1 / 3 / 6 / 12 / 24。</summary>
        public int UpdateCheckHours = 6;
        /// <summary>不监控的会话（"provider:sessionId"）；新会话默认都监控。</summary>
        public string[] MutedSessions = new string[0];
        /// <summary>界面缩放百分比：0 = 跟随系统；100/125/150/175/200。</summary>
        public int UiScalePercent;

        // ---- 外部通知（飞书 / SMTP）----
        /// <summary>外部推送总开关（离开电脑也能收到提醒）。默认关闭。</summary>
        public bool ExternalNotify;
        /// <summary>外发内容级别：1 仅状态 / 2 +标题·项目 / 3 +摘要 / 4 +问题与选项·最后提问。隐私模式强制按 1。</summary>
        public int ExternalDetail = 2;
        public bool FeishuEnabled;
        public string FeishuWebhook = "";
        public string FeishuSecret = "";
        public bool QmsgEnabled;
        public string QmsgKey = "";
        public bool SmtpEnabled;
        /// <summary>邮箱类型预设：custom / qq / 163 / 126 / gmail / outlook。</summary>
        public string SmtpPreset = "custom";
        public string SmtpHost = "";
        public int SmtpPort = 587;
        public string SmtpUser = "";
        public string SmtpPass = "";
        public string SmtpFrom = "";
        public string SmtpTo = "";
        /// <summary>暂离模式：用户手动标记「不在电脑边」（外部推送只在不在电脑边时发送）。</summary>
        public bool AwayMode;
        /// <summary>锁屏/休眠/屏保时自动推送（即使外部推送总开关关闭）。</summary>
        public bool PushOnLocked;
        /// <summary>外部渠道优先级顺序（"feishu" / "qmsg" / "smtp"）：依次尝试，成功即停。</summary>
        public string[] ChannelOrder = DefaultChannelOrder();
        /// <summary>设置页收起的分区：general / update / monitor / external。</summary>
        public string[] CollapsedSections = DefaultCollapsedSections();

        public static string[] DefaultCollapsedSections()
        {
            return new string[] { "update", "monitor" };
        }

        public static bool IsSectionKey(string key)
        {
            return key == "general" || key == "update" || key == "monitor" || key == "external";
        }

        public static string[] NormalizeCollapsedSections(string[] input)
        {
            List<string> list = new List<string>();
            if (input != null)
            {
                for (int i = 0; i < input.Length; i++)
                {
                    string k = (input[i] ?? "").Trim().ToLowerInvariant();
                    if (!IsSectionKey(k) || list.Contains(k)) continue;
                    list.Add(k);
                }
            }
            return list.ToArray();
        }

        public static string[] DefaultChannelOrder()
        {
            return new string[] { "feishu", "qmsg", "smtp" };
        }

        public static string NormalizeSmtpPreset(string preset)
        {
            string p = (preset ?? "").Trim().ToLowerInvariant();
            if (p == "qq" || p == "163" || p == "126" || p == "gmail" || p == "outlook") return p;
            return "custom";
        }

        public static void SmtpPresetHostPort(string preset, out string host, out int port)
        {
            switch (NormalizeSmtpPreset(preset))
            {
                case "qq": host = "smtp.qq.com"; port = 465; return;
                case "163": host = "smtp.163.com"; port = 465; return;
                case "126": host = "smtp.126.com"; port = 465; return;
                case "gmail": host = "smtp.gmail.com"; port = 587; return;
                case "outlook": host = "smtp.office365.com"; port = 587; return;
                default: host = ""; port = 587; return;
            }
        }

        public static string[] NormalizeChannelOrder(string[] input)
        {
            string[] defaults = DefaultChannelOrder();
            List<string> list = new List<string>();
            if (input != null)
            {
                for (int i = 0; i < input.Length; i++)
                {
                    string k = (input[i] ?? "").Trim().ToLowerInvariant();
                    if (!IsChannelKey(k) || list.Contains(k)) continue;
                    list.Add(k);
                }
            }
            for (int i = 0; i < defaults.Length; i++)
            {
                if (!list.Contains(defaults[i])) list.Add(defaults[i]);
            }
            return list.ToArray();
        }

        public static bool IsChannelKey(string key)
        {
            return key == "feishu" || key == "qmsg" || key == "smtp";
        }

        public bool IsMuted(SessionInfo s)
        {
            if (s == null || string.IsNullOrEmpty(s.SessionId) || MutedSessions == null) return false;
            string key = MuteKey(s);
            for (int i = 0; i < MutedSessions.Length; i++)
                if (string.Equals(MutedSessions[i], key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void SetMuted(SessionInfo s, bool muted)
        {
            if (s == null || string.IsNullOrEmpty(s.SessionId)) return;
            string key = MuteKey(s);
            List<string> list = new List<string>(MutedSessions ?? new string[0]);
            list.RemoveAll(delegate(string k)
            {
                return string.Equals(k, key, StringComparison.OrdinalIgnoreCase);
            });
            if (muted) list.Add(key);
            MutedSessions = list.ToArray();
        }

        private static string MuteKey(SessionInfo s)
        {
            return (s.Provider ?? "").ToLowerInvariant() + ":" + s.SessionId;
        }
        public double Opacity = 1.0;
        public bool StartMinimized;

        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return s;
                string text = File.ReadAllText(Paths.SettingsFile);
                if (string.IsNullOrEmpty(text.Trim())) return s;
                object raw = Ser.DeserializeObject(text);
                Dictionary<string, object> d = raw as System.Collections.Generic.Dictionary<string, object>;
                if (d == null) return s;
                s.ApplyDictionary(d);
            }
            catch
            {
                // 配置坏了就用默认值，不影响运行
            }
            return s;
        }

        /// <summary>把配置字典应用到当前对象（缺失字段保持默认值）。Load 与配置导入共用。</summary>
        public void ApplyDictionary(Dictionary<string, object> d)
        {
            if (d == null) return;
            MainPos = Ints(d, "mainPos") ?? MainPos;
            MainSize = Ints(d, "mainSize") ?? MainSize;
            MainDpi = (int)Json.Long(d, "mainDpi", MainDpi);
            OverviewPos = Ints(d, "overviewPos") ?? OverviewPos;
            TopMost = Json.Bool(d, "topMost", TopMost);
            OverviewVisible = Json.Bool(d, "overviewVisible", OverviewVisible);
            Notify = Json.Bool(d, "notify", Notify);
            Sound = Json.Bool(d, "sound", Sound);
            NotifyNeeds = Json.Bool(d, "notifyNeeds", NotifyNeeds);
            NotifyDone = Json.Bool(d, "notifyDone", NotifyDone);
            NotifyError = Json.Bool(d, "notifyError", NotifyError);
            AutoStart = Json.Bool(d, "autoStart", AutoStart);
            ShowOffline = Json.Bool(d, "showOffline", ShowOffline);
            SortByState = Json.Bool(d, "sortByState", SortByState);
            HooksEnabled = Json.Bool(d, "hooksEnabled", HooksEnabled);
            PrivacyMode = Json.Bool(d, "privacyMode", PrivacyMode);
            MonitorClaude = Json.Bool(d, "monitorClaude", MonitorClaude);
            MonitorCodex = Json.Bool(d, "monitorCodex", MonitorCodex);
            MonitorDsh = Json.Bool(d, "monitorDsh", MonitorDsh);
            HideAfterJump = Json.Bool(d, "hideAfterJump", HideAfterJump);
            JumpHideHintShown = Json.Bool(d, "jumpHideHintShown", JumpHideHintShown);
            AutoCheckUpdate = Json.Bool(d, "autoCheckUpdate", AutoCheckUpdate);
            UpdateCheckHours = (int)Json.Long(d, "updateCheckHours", UpdateCheckHours);
            if (UpdateCheckHours < 1 || UpdateCheckHours > 24) UpdateCheckHours = 6;
            MutedSessions = Strings(d, "mutedSessions");
            UiScalePercent = (int)Json.Long(d, "uiScalePercent", UiScalePercent);
            if (UiScalePercent != 0 && UiScalePercent != 100 && UiScalePercent != 125 &&
                UiScalePercent != 150 && UiScalePercent != 175 && UiScalePercent != 200)
                UiScalePercent = 0;
            Opacity = Number(d, "opacity", Opacity);
            StartMinimized = Json.Bool(d, "startMinimized", StartMinimized);

            ExternalNotify = Json.Bool(d, "externalNotify", ExternalNotify);
            ExternalDetail = (int)Json.Long(d, "externalDetail", ExternalDetail);
            if (ExternalDetail < 1 || ExternalDetail > 4) ExternalDetail = 2;
            FeishuEnabled = Json.Bool(d, "feishuEnabled", FeishuEnabled);
            FeishuWebhook = Json.Str(d, "feishuWebhook");
            FeishuSecret = Json.Str(d, "feishuSecret");
            QmsgEnabled = Json.Bool(d, "qmsgEnabled", QmsgEnabled);
            QmsgKey = Json.Str(d, "qmsgKey");
            SmtpEnabled = Json.Bool(d, "smtpEnabled", SmtpEnabled);
            SmtpPreset = NormalizeSmtpPreset(Json.Str(d, "smtpPreset"));
            SmtpHost = Json.Str(d, "smtpHost");
            SmtpPort = (int)Json.Long(d, "smtpPort", SmtpPort);
            if (SmtpPort < 1 || SmtpPort > 65535) SmtpPort = 587;
            SmtpUser = Json.Str(d, "smtpUser");
            SmtpPass = Json.Str(d, "smtpPass");
            SmtpFrom = Json.Str(d, "smtpFrom");
            SmtpTo = Json.Str(d, "smtpTo");
            AwayMode = Json.Bool(d, "awayMode", AwayMode);
            PushOnLocked = Json.Bool(d, "pushOnLocked", PushOnLocked);
            if (d.ContainsKey("channelOrder")) ChannelOrder = NormalizeChannelOrder(Strings(d, "channelOrder"));
            if (d.ContainsKey("collapsedSections")) CollapsedSections = NormalizeCollapsedSections(Strings(d, "collapsedSections"));
        }

        private static double Number(Dictionary<string, object> d, string key, double def)
        {
            if (d == null || !d.ContainsKey(key)) return def;
            try { return Convert.ToDouble(d[key], CultureInfo.InvariantCulture); }
            catch { return def; }
        }

        private static int[] Ints(Dictionary<string, object> d, string key)
        {
            object[] a = Json.List(d, key);
            if (a == null || a.Length < 2) return null;
            try
            {
                return new int[]
                {
                    Convert.ToInt32(a[0], CultureInfo.InvariantCulture),
                    Convert.ToInt32(a[1], CultureInfo.InvariantCulture)
                };
            }
            catch { return null; }
        }

        private static string[] Strings(Dictionary<string, object> d, string key)
        {
            object[] a = Json.List(d, key);
            if (a == null) return new string[0];
            List<string> list = new List<string>();
            for (int i = 0; i < a.Length; i++)
            {
                string v = a[i] as string;
                if (!string.IsNullOrEmpty(v)) list.Add(v);
            }
            return list.ToArray();
        }

        public Dictionary<string, object> ToDictionary(bool includeLocal)
        {
            System.Collections.Generic.Dictionary<string, object> d =
                new System.Collections.Generic.Dictionary<string, object>();
            if (includeLocal)
            {
                d["mainPos"] = MainPos;
                d["mainSize"] = MainSize;
                d["mainDpi"] = MainDpi;
                d["overviewPos"] = OverviewPos;
                d["overviewVisible"] = OverviewVisible;
                d["jumpHideHintShown"] = JumpHideHintShown;
                d["hooksEnabled"] = HooksEnabled;
            }
            d["topMost"] = TopMost;
            d["notify"] = Notify;
            d["sound"] = Sound;
            d["notifyNeeds"] = NotifyNeeds;
            d["notifyDone"] = NotifyDone;
            d["notifyError"] = NotifyError;
            d["autoStart"] = AutoStart;
            d["showOffline"] = ShowOffline;
            d["sortByState"] = SortByState;
            d["privacyMode"] = PrivacyMode;
            d["monitorClaude"] = MonitorClaude;
            d["monitorCodex"] = MonitorCodex;
            d["monitorDsh"] = MonitorDsh;
            d["hideAfterJump"] = HideAfterJump;
            d["autoCheckUpdate"] = AutoCheckUpdate;
            d["updateCheckHours"] = UpdateCheckHours;
            d["mutedSessions"] = MutedSessions;
            d["uiScalePercent"] = UiScalePercent;
            d["opacity"] = Opacity;
            d["startMinimized"] = StartMinimized;
            d["externalNotify"] = ExternalNotify;
            d["externalDetail"] = ExternalDetail;
            d["feishuEnabled"] = FeishuEnabled;
            d["feishuWebhook"] = FeishuWebhook ?? "";
            d["feishuSecret"] = FeishuSecret ?? "";
            d["qmsgEnabled"] = QmsgEnabled;
            d["qmsgKey"] = QmsgKey ?? "";
            d["smtpEnabled"] = SmtpEnabled;
            d["smtpPreset"] = NormalizeSmtpPreset(SmtpPreset);
            d["smtpHost"] = SmtpHost ?? "";
            d["smtpPort"] = SmtpPort;
            d["smtpUser"] = SmtpUser ?? "";
            d["smtpPass"] = SmtpPass ?? "";
            d["smtpFrom"] = SmtpFrom ?? "";
            d["smtpTo"] = SmtpTo ?? "";
            d["awayMode"] = AwayMode;
            d["pushOnLocked"] = PushOnLocked;
            d["channelOrder"] = NormalizeChannelOrder(ChannelOrder);
            d["collapsedSections"] = NormalizeCollapsedSections(CollapsedSections);
            return d;
        }

        /// <summary>导入配置用：拷入可移植字段，保留本机窗口位置/尺寸/hooks 等本机状态。</summary>
        public void CopyPortableFrom(AppSettings o)
        {
            if (o == null) return;
            TopMost = o.TopMost;
            Notify = o.Notify;
            Sound = o.Sound;
            NotifyNeeds = o.NotifyNeeds;
            NotifyDone = o.NotifyDone;
            NotifyError = o.NotifyError;
            AutoStart = o.AutoStart;
            ShowOffline = o.ShowOffline;
            SortByState = o.SortByState;
            PrivacyMode = o.PrivacyMode;
            MonitorClaude = o.MonitorClaude;
            MonitorCodex = o.MonitorCodex;
            MonitorDsh = o.MonitorDsh;
            HideAfterJump = o.HideAfterJump;
            AutoCheckUpdate = o.AutoCheckUpdate;
            UpdateCheckHours = o.UpdateCheckHours;
            MutedSessions = o.MutedSessions != null ? (string[])o.MutedSessions.Clone() : new string[0];
            UiScalePercent = o.UiScalePercent;
            Opacity = o.Opacity;
            StartMinimized = o.StartMinimized;
            ExternalNotify = o.ExternalNotify;
            ExternalDetail = o.ExternalDetail;
            FeishuEnabled = o.FeishuEnabled;
            FeishuWebhook = o.FeishuWebhook ?? "";
            FeishuSecret = o.FeishuSecret ?? "";
            QmsgEnabled = o.QmsgEnabled;
            QmsgKey = o.QmsgKey ?? "";
            SmtpEnabled = o.SmtpEnabled;
            SmtpPreset = NormalizeSmtpPreset(o.SmtpPreset);
            SmtpHost = o.SmtpHost ?? "";
            SmtpPort = o.SmtpPort;
            SmtpUser = o.SmtpUser ?? "";
            SmtpPass = o.SmtpPass ?? "";
            SmtpFrom = o.SmtpFrom ?? "";
            SmtpTo = o.SmtpTo ?? "";
            AwayMode = o.AwayMode;
            PushOnLocked = o.PushOnLocked;
            ChannelOrder = NormalizeChannelOrder(o.ChannelOrder);
            CollapsedSections = NormalizeCollapsedSections(o.CollapsedSections);
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.AppData);
                Dictionary<string, object> d = ToDictionary(true);
                File.WriteAllText(Paths.SettingsFile, Json.Pretty(d), new System.Text.UTF8Encoding(false));
            }
            catch
            {
                // 存不下就算了，下次还能跑
            }
        }
    }

    internal static class Paths
    {
        public static string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static string ClaudeDir = Path.Combine(Home, ".claude");
        public static string SessionsDir = Path.Combine(ClaudeDir, "sessions");
        public static string ProjectsDir = Path.Combine(ClaudeDir, "projects");
        public static string AppData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeTrafficLight");
        public static string LocalData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeTrafficLight");
        public static string EventsDir = Path.Combine(LocalData, "events");
        public static string SettingsFile = Path.Combine(AppData, "settings.json");
        public static string ClaudeSettingsFile = Path.Combine(ClaudeDir, "settings.json");
        public static string ExePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
    }

    /// <summary>
    /// 多显示器兜底：窗口在副屏上就留在副屏，别按主屏工作区去夹。
    /// 只有窗口已经不在任何一块屏幕上（比如显示器被拔掉）才挪回来。
    /// </summary>
    internal static class ScreenUtil
    {
        /// <summary>至少一半面积落在某块屏幕的工作区里，就当它是可见的、不动它。</summary>
        public static bool IsReasonablyVisible(Rectangle b)
        {
            long area = (long)b.Width * b.Height;
            if (area <= 0) return false;

            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                Rectangle x = Rectangle.Intersect(b, screens[i].WorkingArea);
                if (x.Width > 0 && x.Height > 0 && (long)x.Width * x.Height * 2 >= area)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 可见就不动；不可见则夹到离它最近的那块屏幕里。
        /// 跨屏只露出一小块也算"不可见"，会被拉回交集最大的那块屏。
        /// </summary>
        public static Point KeepVisible(Rectangle b)
        {
            if (IsReasonablyVisible(b)) return b.Location;

            Rectangle wa = Screen.FromRectangle(b).WorkingArea;
            int x = b.X, y = b.Y;

            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
            if (x + b.Width > wa.Right) x = wa.Right - b.Width;
            if (y + b.Height > wa.Bottom) y = wa.Bottom - b.Height;

            // 窗口比工作区还大时，保证左上角仍然可见
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;

            return new Point(x, y);
        }
    }

    /// <summary>开机自启：写 HKCU\...\Run。安装包也写这份，应用启动时按它校准设置。</summary>
    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool IsEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k =
                    Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    if (k == null) return false;
                    string v = k.GetValue(AppInfo.RunValueName) as string;
                    if (string.IsNullOrEmpty(v)) return false;
                    return v.IndexOf(Paths.ExePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k =
                    Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on)
                        k.SetValue(AppInfo.RunValueName, "\"" + Paths.ExePath + "\" --minimized");
                    else
                        k.DeleteValue(AppInfo.RunValueName, false);
                }
            }
            catch { }
        }
    }
}
