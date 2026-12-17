using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ClaudeTrafficLight
{
    internal sealed class PushMessage
    {
        public string Kind = "";
        public string Title = "";
        public string Content = "";
    }

    /// <summary>「仅状态」级别里附带的所有对话当前状态（不含标题，隐私安全）。</summary>
    internal sealed class PushStatusItem
    {
        public string Name = "";
        public SessState State;
    }

    /// <summary>按内容级别（并有隐私模式封顶）把状态变化事件构造成外发文本；支持用户自定义模板。</summary>
    internal static class PushMessageBuilder
    {
        public const string DefaultTemplate =
            "{headline}\n" +
            "{metaLine}\n" +
            "\n" +
            "{summaryLine}\n" +
            "{questionLine}\n" +
            "{optionsLines}\n" +
            "{lastPromptLine}\n" +
            "{allStatusBlock}\n" +
            "\n" +
            "{footerLine}";

        private static readonly Regex TokenRegex =
            new Regex(@"\{([a-zA-Z][a-zA-Z0-9_]*)\}", RegexOptions.Compiled);

        public static int EffectiveLevel(AppSettings s)
        {
            if (s == null) return 1;
            if (s.PrivacyMode) return 1;
            int l = s.ExternalDetail;
            if (l < 1) l = 1;
            if (l > 4) l = 4;
            return l;
        }

        public static string KindText(string kind)
        {
            if (kind == "needs") return "需要你回答";
            if (kind == "error") return "出错";
            return "已完成";
        }

        private static string KindEmoji(string kind)
        {
            if (kind == "needs") return "🔴";
            if (kind == "error") return "🟣";
            return "🟢";
        }

        private static string StateEmoji(SessState st)
        {
            switch (st)
            {
                case SessState.NeedsInput: return "🔴";
                case SessState.Working: return "🟡";
                case SessState.Done: return "🟢";
                case SessState.Error: return "🟣";
                default: return "⚪";
            }
        }

        private static string StateText(SessState st)
        {
            switch (st)
            {
                case SessState.NeedsInput: return "需要你回答";
                case SessState.Working: return "工作中";
                case SessState.Done: return "已完成";
                case SessState.Error: return "出错";
                default: return "已结束";
            }
        }

        public static PushMessage Build(MonitorEvent ev, AppSettings s)
        {
            return Build(ev, s, null);
        }

        public static PushMessage Build(MonitorEvent ev, AppSettings s, List<PushStatusItem> allStatus)
        {
            PushMessage m = new PushMessage();
            m.Kind = ev.Kind ?? "";
            int level = EffectiveLevel(s);
            SessionInfo si = ev.Session;
            string kind = ev.Kind ?? "";
            string provider = Ui.ProviderLabel(si.Provider);
            string status = KindText(kind);
            string emoji = KindEmoji(kind);

            string title = level >= 2 ? Ui.Shorten(si.DisplayTitle(), 60) : "";
            string project = level >= 2 ? Ui.Shorten(si.ProjectName, 50) : "";
            string summary = level >= 3 ? Ui.Shorten(ev.Text, 180) : "";
            string q = "";
            string qHeader = "";
            string options = "";
            string lastPrompt = "";
            if (level >= 4)
            {
                q = si.PendingQuestion;
                if (string.IsNullOrEmpty(q)) q = si.WaitingFor;
                q = Ui.Shorten(q, 300);
                qHeader = Ui.Shorten(si.PendingHeader, 40);
                options = FormatOptions(si.PendingOptions);
                lastPrompt = Ui.Shorten(si.LastPrompt, 180);
            }

            string time = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            string host = (s.ShowHostInNotify && !s.PrivacyMode) ? Environment.MachineName : "";
            string hostSuffix = string.IsNullOrEmpty(host) ? "" : " · " + host;

            string headline;
            if (level == 1)
                headline = emoji + " " + provider + " " + status;
            else
                headline = emoji + " " + status + (string.IsNullOrEmpty(title) ? " · " + provider : " · " + title);

            string metaLine = "";
            if (level >= 2)
            {
                metaLine = provider;
                if (!string.IsNullOrEmpty(project) && !string.Equals(project, title, StringComparison.OrdinalIgnoreCase))
                    metaLine += " · " + project;
            }

            string summaryLine = "";
            if (!string.IsNullOrEmpty(summary))
            {
                if (kind == "error") summaryLine = "⚠️ 错误：" + summary;
                else if (kind == "done") summaryLine = "📝 摘要：" + summary;
                else summaryLine = "💬 摘要：" + summary;
            }

            string questionLine = "";
            if (!string.IsNullOrEmpty(q))
            {
                if (!string.IsNullOrEmpty(qHeader)) questionLine = "❓ 问题（" + qHeader + "）：" + q;
                else questionLine = "❓ 问题：" + q;
            }

            string optionsLines = string.IsNullOrEmpty(options) ? "" : "选项：" + options;
            string lastPromptLine = string.IsNullOrEmpty(lastPrompt) ? "" : "💭 最后提问：" + lastPrompt;
            string allStatusBlock = level == 1 ? BuildAllStatus(allStatus) : "";
            string footerLine = "🕒 " + time + hostSuffix;

            m.Title = Ui.Shorten(BuildSubject(level, kind, status, provider, title), 90);

            Dictionary<string, string> tokens = new Dictionary<string, string>(StringComparer.Ordinal);
            tokens["emoji"] = emoji;
            tokens["status"] = status;
            tokens["kind"] = kind;
            tokens["provider"] = provider;
            tokens["title"] = title;
            tokens["project"] = project;
            tokens["summary"] = summary;
            tokens["error"] = kind == "error" ? summary : "";
            tokens["question"] = q;
            tokens["questionHeader"] = qHeader;
            tokens["options"] = options;
            tokens["lastPrompt"] = lastPrompt;
            tokens["time"] = time;
            tokens["host"] = host;
            tokens["sessionId"] = si.SessionId ?? "";
            tokens["level"] = level.ToString(CultureInfo.InvariantCulture);
            tokens["headline"] = headline;
            tokens["metaLine"] = metaLine;
            tokens["summaryLine"] = summaryLine;
            tokens["questionLine"] = questionLine;
            tokens["optionsLines"] = optionsLines;
            tokens["lastPromptLine"] = lastPromptLine;
            tokens["allStatusBlock"] = allStatusBlock;
            tokens["footerLine"] = footerLine;

            string template = string.IsNullOrEmpty(s.NotifyTemplate) ? DefaultTemplate : s.NotifyTemplate;
            m.Content = RenderTemplate(template, tokens);
            return m;
        }

        private static string BuildSubject(int level, string kind, string status, string provider, string title)
        {
            string t = "[" + status + "] " + provider;
            if (level >= 2 && !string.IsNullOrEmpty(title)) t += " · " + title;
            return t;
        }

        private static string FormatOptions(string[] opts)
        {
            if (opts == null || opts.Length == 0) return "";
            string[] circled = new string[] { "①", "②", "③", "④", "⑤" };
            List<string> parts = new List<string>();
            int n = Math.Min(opts.Length, 5);
            for (int i = 0; i < n; i++)
            {
                string opt = Ui.Shorten(opts[i], 60);
                if (string.IsNullOrEmpty(opt)) continue;
                parts.Add(circled[i] + " " + opt);
            }
            if (parts.Count == 0) return "";
            string s = string.Join("　", parts.ToArray());
            if (opts.Length > 5) s += "　…共 " + opts.Length + " 项";
            return s;
        }

        private static string BuildAllStatus(List<PushStatusItem> all)
        {
            if (all == null || all.Count == 0) return "";
            int total = 0;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].State != SessState.Offline) total++;
            if (total == 0) return "";

            StringBuilder sb = new StringBuilder();
            sb.Append("📊 当前对话（").Append(total).Append("）");
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                PushStatusItem it = all[i];
                if (it == null || it.State == SessState.Offline) continue;
                if (shown >= 12)
                {
                    sb.Append("\n…还有 ").Append(total - shown).Append(" 个对话");
                    break;
                }
                sb.Append("\n").Append(StateEmoji(it.State)).Append(" ")
                  .Append(it.Name).Append(" · ").Append(StateText(it.State));
                shown++;
            }
            return sb.ToString();
        }

        private static string RenderTemplate(string template, Dictionary<string, string> tokens)
        {
            string[] raw = (template ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List<string> collected = new List<string>();
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];
                bool hadToken = TokenRegex.IsMatch(line);
                string expanded = TokenRegex.Replace(line, delegate(Match match)
                {
                    string name = match.Groups[1].Value;
                    string v;
                    if (tokens.TryGetValue(name, out v)) return v;
                    return match.Value;
                });
                if (hadToken && line.Trim().Length > 0 && expanded.Trim().Length == 0) continue;
                string norm = expanded.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] subs = norm.Split('\n');
                for (int j = 0; j < subs.Length; j++) collected.Add(subs[j]);
            }

            List<string> cleaned = new List<string>();
            for (int i = 0; i < collected.Count; i++)
            {
                string line = collected[i].TrimEnd();
                if (line.Trim().Length == 0)
                {
                    if (cleaned.Count == 0) continue;
                    if (cleaned[cleaned.Count - 1].Trim().Length == 0) continue;
                    cleaned.Add("");
                }
                else cleaned.Add(line);
            }
            while (cleaned.Count > 0 && cleaned[cleaned.Count - 1].Trim().Length == 0)
                cleaned.RemoveAt(cleaned.Count - 1);
            return string.Join("\n", cleaned.ToArray());
        }

        public static PushMessage BuildTest(AppSettings s)
        {
            MonitorEvent ev = new MonitorEvent();
            ev.Kind = "needs";
            SessionInfo si = new SessionInfo();
            si.Provider = "claude";
            si.SessionId = "test-session-0001";
            si.Title = "修复登录问题（示例）";
            si.ProjectName = "示例项目";
            si.WaitingFor = "是否允许修改 package.json？";
            si.PendingHeader = "权限请求";
            si.PendingQuestion = "是否允许修改 package.json？";
            si.PendingOptions = new string[] { "允许", "拒绝", "始终允许" };
            si.LastPrompt = "帮我加个重试逻辑";
            ev.Session = si;
            ev.Text = "这是一条测试通知，外部推送已配置成功。";

            List<PushStatusItem> all = new List<PushStatusItem>();
            all.Add(new PushStatusItem { Name = "Claude 1", State = SessState.NeedsInput });
            all.Add(new PushStatusItem { Name = "Claude 2", State = SessState.Working });
            all.Add(new PushStatusItem { Name = "Claude 3", State = SessState.Done });
            all.Add(new PushStatusItem { Name = "Codex 1", State = SessState.Error });

            PushMessage m = Build(ev, s, all);
            m.Kind = "test";
            return m;
        }
    }

    /// <summary>外部渠道的纯发送实现（同步、可被后台线程调用）。成功返回 ""，失败返回简短原因。</summary>
    internal static class PushChannels
    {
        private static readonly object QmsgSync = new object();
        private static DateTime QmsgLast = DateTime.MinValue;

        public static string SendTest(string channel, AppSettings s)
        {
            PushMessage m = PushMessageBuilder.BuildTest(s);
            string err;
            if (channel == "feishu") err = SendFeishu(m, s.FeishuWebhook, s.FeishuSecret);
            else if (channel == "qmsg") err = SendQmsg(m, s.QmsgKey);
            else if (channel == "smtp") err = SendSmtp(m, s.SmtpHost, s.SmtpPort, s.SmtpUser, s.SmtpPass, s.SmtpFrom, s.SmtpTo);
            else err = "未知渠道";

            if (string.IsNullOrEmpty(err)) Log.Write("push " + channel + " test ok");
            else Log.Write("push " + channel + " test fail: " + Ui.Shorten(err, 100));
            return err;
        }

        /// <summary>Qmsg酱会拦截 URL / IPv4 / 连续数字串；发送前先替换掉这些字符串。</summary>
        public static string SanitizeQmsg(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string t = Regex.Replace(text, @"https?://\S+", "[链接]");
            t = Regex.Replace(t, @"\b\d{1,3}(\.\d{1,3}){3}\b", "[IP]");
            t = Regex.Replace(t, @"\d{4,}", "[数字]");
            return t;
        }

        public static string SendQmsg(PushMessage m, string key)
        {
            if (string.IsNullOrEmpty(key) || key.Trim().Length == 0) return "请先填写 Qmsg 酱 Key";
            key = key.Trim();
            string msg = SanitizeQmsg(m.Content);
            if (msg.Length > 1800) msg = msg.Substring(0, 1799) + "…";
            try
            {
                // 同一 API Key 每 3 秒最多提交一次
                lock (QmsgSync)
                {
                    double wait = 3.1 - (DateTime.UtcNow - QmsgLast).TotalSeconds;
                    if (wait > 0 && wait <= 3.1) Thread.Sleep((int)(wait * 1000));
                    QmsgLast = DateTime.UtcNow;
                }

                string url = "https://qmsg.zendee.cn/v3/jsend/" + Uri.EscapeDataString(key);
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["msg"] = msg;
                int status;
                string body = HttpPostJson(url, Json.Stringify(d), 10000, out status);
                Dictionary<string, object> r = Json.ParseObject(body);
                if (r == null) return "Qmsg 酱返回不是合法 JSON（HTTP " + status + "）";
                if (Json.Bool(r, "success", false)) return "";
                string reason = Json.Str(r, "message");
                if (string.IsNullOrEmpty(reason)) reason = Json.Str(r, "reason");
                if (string.IsNullOrEmpty(reason)) reason = Json.Str(r, "msg");
                if (string.IsNullOrEmpty(reason)) reason = "code=" + Json.Long(r, "code", -1);
                return Ui.Shorten(reason, 120);
            }
            catch (Exception ex)
            {
                return DescribeError(ex);
            }
        }

        public static string SendFeishu(PushMessage m, string webhook, string secret)
        {
            if (string.IsNullOrEmpty(webhook) || webhook.Trim().Length == 0) return "请先填写飞书 Webhook URL";
            webhook = webhook.Trim();
            if (!webhook.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !webhook.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "Webhook 地址需以 https:// 开头";
            Uri uri;
            if (!Uri.TryCreate(webhook, UriKind.Absolute, out uri)) return "Webhook 地址格式不正确";

            try
            {
                Dictionary<string, object> content = new Dictionary<string, object>();
                content["text"] = m.Content;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["msg_type"] = "text";
                d["content"] = content;
                if (!string.IsNullOrEmpty(secret) && secret.Trim().Length > 0)
                {
                    string ts = UnixNow().ToString(CultureInfo.InvariantCulture);
                    d["timestamp"] = ts;
                    d["sign"] = FeishuSign(ts, secret.Trim());
                }
                int status;
                string body = HttpPostJson(webhook, Json.Stringify(d), 10000, out status);
                Dictionary<string, object> r = Json.ParseObject(body);
                if (r == null) return "飞书返回不是合法 JSON（HTTP " + status + "）";
                long code = Json.Long(r, "code", -1);
                if (code == 0) return "";
                string msg = Json.Str(r, "msg");
                if (string.IsNullOrEmpty(msg)) msg = Json.Str(r, "StatusMessage");
                if (string.IsNullOrEmpty(msg)) msg = "code=" + code;
                return Ui.Shorten(msg, 120);
            }
            catch (Exception ex)
            {
                return DescribeError(ex);
            }
        }

        public static string SendSmtp(PushMessage m, string host, int port, string user, string pass, string from, string to)
        {
            if (string.IsNullOrEmpty(host) || host.Trim().Length == 0) return "请填写 SMTP 服务器";
            if (port < 1 || port > 65535) return "SMTP 端口不合法";
            if (string.IsNullOrEmpty(user) || user.Trim().Length == 0) return "请填写 SMTP 账号";
            if (string.IsNullOrEmpty(to) || to.Trim().Length == 0) return "请填写收件人";
            string f = string.IsNullOrEmpty(from) ? user.Trim() : from.Trim();
            try
            {
                return SmtpMail.Send(host.Trim(), port, user.Trim(), pass ?? "", f, to.Trim(), m.Title, m.Content);
            }
            catch (Exception ex)
            {
                return DescribeError(ex);
            }
        }

        private static string FeishuSign(string timestamp, string secret)
        {
            string key = timestamp + "\n" + secret;
            using (HMACSHA256 h = new HMACSHA256(Encoding.UTF8.GetBytes(key)))
            {
                byte[] hash = h.ComputeHash(new byte[0]);
                return Convert.ToBase64String(hash);
            }
        }

        private static long UnixNow()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private static string HttpPostJson(string url, string json, int timeoutMs, out int statusCode)
        {
            statusCode = 0;
            EnableTls();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Accept = "application/json";
                req.UserAgent = "ClaudeTrafficLight/" + AppInfo.Version;
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                byte[] data = Encoding.UTF8.GetBytes(json ?? "");
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream())
                    s.Write(data, 0, data.Length);
                using (WebResponse resp = req.GetResponse())
                using (Stream rs = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
                {
                    statusCode = (int)((HttpWebResponse)resp).StatusCode;
                    return sr.ReadToEnd();
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse r = wex.Response as HttpWebResponse;
                if (r != null)
                {
                    int code = (int)r.StatusCode;
                    string desc = r.StatusDescription;
                    string text = "";
                    try
                    {
                        using (Stream es = r.GetResponseStream())
                        using (StreamReader er = new StreamReader(es, Encoding.UTF8))
                            text = er.ReadToEnd();
                    }
                    catch { }
                    try { r.Close(); } catch { }
                    statusCode = code;
                    if (!string.IsNullOrEmpty(text))
                        throw new Exception("HTTP " + code + "：" + Ui.Shorten(text.Trim(), 120));
                    throw new Exception("HTTP " + code + (string.IsNullOrEmpty(desc) ? "" : " " + desc));
                }
                throw new Exception(DescribeWebException(wex));
            }
        }

        private static void EnableTls()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } // TLS 1.2
            catch { }
        }

        private static string DescribeError(Exception ex)
        {
            WebException wex = ex as WebException;
            if (wex != null) return DescribeWebException(wex);
            string msg = ex.Message;
            if (string.IsNullOrEmpty(msg)) msg = ex.GetType().Name;
            return Ui.Shorten(msg, 120);
        }

        private static string DescribeWebException(WebException wex)
        {
            switch (wex.Status)
            {
                case WebExceptionStatus.Timeout: return "网络超时";
                case WebExceptionStatus.ConnectFailure: return "无法连接服务器";
                case WebExceptionStatus.NameResolutionFailure: return "域名解析失败";
                case WebExceptionStatus.TrustFailure: return "TLS 证书校验失败";
                case WebExceptionStatus.SecureChannelFailure: return "TLS 握手失败";
                case WebExceptionStatus.ProtocolError: return "服务器返回错误";
                default: return "网络错误（" + wex.Status + "）";
            }
        }
    }

    /// <summary>外部推送队列：UI 线程只入队，后台线程按当前设置向已启用的渠道发送。</summary>
    internal sealed class ExternalNotify : IDisposable
    {
        private sealed class QueuedPush
        {
            public MonitorEvent Event;
            public List<PushStatusItem> Statuses;
        }

        private const int MaxQueue = 60;
        private readonly AppSettings _settings;
        private readonly object _sync = new object();
        private readonly Queue<QueuedPush> _queue = new Queue<QueuedPush>();
        private readonly Thread _thread;
        private volatile bool _stop;

        public ExternalNotify(AppSettings settings)
        {
            _settings = settings;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.Name = "ExternalNotify";
            _thread.Start();
        }

        public void Notify(MonitorEvent ev)
        {
            Notify(ev, null);
        }

        public void Notify(MonitorEvent ev, List<PushStatusItem> allStatus)
        {
            if (ev == null || ev.Session == null) return;
            QueuedPush qp = new QueuedPush();
            qp.Event = ev;
            qp.Statuses = allStatus != null ? new List<PushStatusItem>(allStatus) : null;
            lock (_sync)
            {
                if (_stop) return;
                if (_queue.Count >= MaxQueue)
                {
                    _queue.Dequeue();
                    Log.Write("push queue full, drop oldest");
                }
                _queue.Enqueue(qp);
                System.Threading.Monitor.Pulse(_sync);
            }
        }

        private void Run()
        {
            while (true)
            {
                QueuedPush item = null;
                lock (_sync)
                {
                    while (_queue.Count == 0 && !_stop)
                        System.Threading.Monitor.Wait(_sync);
                    if (_stop && _queue.Count == 0) return;
                    if (_queue.Count > 0) item = _queue.Dequeue();
                }
                if (item == null) continue;
                try { Dispatch(item.Event, item.Statuses); }
                catch (Exception ex) { Log.Write("push error: " + ex.GetType().Name); }
            }
        }

        private void Dispatch(MonitorEvent ev, List<PushStatusItem> allStatus)
        {
            AppSettings s = _settings;
            PushMessage m = PushMessageBuilder.Build(ev, s, allStatus);
            string kind = ev.Kind ?? "";
            string[] order = AppSettings.NormalizeChannelOrder(s.ChannelOrder);
            bool anyEnabled = false;

            // 按用户配置的优先级依次尝试：第一个成功就停；失败/超时自动降级下一个
            for (int i = 0; i < order.Length; i++)
            {
                string ch = order[i];
                if (ch == "feishu")
                {
                    if (!s.FeishuEnabled) continue;
                    anyEnabled = true;
                    string err = PushChannels.SendFeishu(m, s.FeishuWebhook, s.FeishuSecret);
                    LogPush("feishu", kind, err);
                    if (string.IsNullOrEmpty(err)) return;
                }
                else if (ch == "qmsg")
                {
                    if (!s.QmsgEnabled) continue;
                    anyEnabled = true;
                    string err = PushChannels.SendQmsg(m, s.QmsgKey);
                    LogPush("qmsg", kind, err);
                    if (string.IsNullOrEmpty(err)) return;
                }
                else if (ch == "smtp")
                {
                    if (!s.SmtpEnabled) continue;
                    anyEnabled = true;
                    string err = PushChannels.SendSmtp(m, s.SmtpHost, s.SmtpPort, s.SmtpUser, s.SmtpPass, s.SmtpFrom, s.SmtpTo);
                    LogPush("smtp", kind, err);
                    if (string.IsNullOrEmpty(err)) return;
                }
            }
            if (anyEnabled) Log.Write("push all enabled channels failed for " + kind);
        }

        private static void LogPush(string channel, string kind, string err)
        {
            if (string.IsNullOrEmpty(err)) Log.Write("push " + channel + " " + kind + " ok");
            else Log.Write("push " + channel + " " + kind + " fail: " + Ui.Shorten(err, 100));
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_stop) return;
                _stop = true;
                _queue.Clear();
                System.Threading.Monitor.PulseAll(_sync);
            }
            try
            {
                if (_thread != null && _thread.IsAlive) _thread.Join(800);
            }
            catch { }
        }
    }
}
