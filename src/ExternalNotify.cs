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

    /// <summary>按内容级别（并有隐私模式封顶）把状态变化事件构造成外发文本。</summary>
    internal static class PushMessageBuilder
    {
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

        public static PushMessage Build(MonitorEvent ev, AppSettings s)
        {
            PushMessage m = new PushMessage();
            m.Kind = ev.Kind ?? "";
            int level = EffectiveLevel(s);
            SessionInfo si = ev.Session;
            string provider = Ui.ProviderLabel(si.Provider);
            string kindText = KindText(ev.Kind);
            string time = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

            string title = "[" + provider + "] " + kindText;
            if (level >= 2)
            {
                string dt = Ui.Shorten(si.DisplayTitle(), 50);
                if (!string.IsNullOrEmpty(dt)) title += " · " + dt;
            }
            m.Title = Ui.Shorten(title, 80);

            StringBuilder sb = new StringBuilder();
            sb.Append("[").Append(provider).Append("] ").Append(kindText).Append(" · ").Append(time);

            if (level >= 2)
            {
                string dt = Ui.Shorten(si.DisplayTitle(), 80);
                if (!string.IsNullOrEmpty(dt)) sb.Append("\n会话：").Append(dt);
                string pn = Ui.Shorten(si.ProjectName, 80);
                if (!string.IsNullOrEmpty(pn) && !string.Equals(pn, dt, StringComparison.OrdinalIgnoreCase))
                    sb.Append("\n项目：").Append(pn);
            }

            if (level >= 3)
            {
                string sum = Ui.Shorten(ev.Text, 180);
                if (!string.IsNullOrEmpty(sum)) sb.Append("\n摘要：").Append(sum);
            }

            if (level >= 4)
            {
                string q = si.PendingQuestion;
                if (string.IsNullOrEmpty(q)) q = si.WaitingFor;
                q = Ui.Shorten(q, 300);
                if (!string.IsNullOrEmpty(q))
                {
                    if (!string.IsNullOrEmpty(si.PendingHeader))
                        sb.Append("\n问题（").Append(Ui.Shorten(si.PendingHeader, 40)).Append("）：").Append(q);
                    else
                        sb.Append("\n问题：").Append(q);
                }

                if (si.PendingOptions != null && si.PendingOptions.Length > 0)
                {
                    sb.Append("\n选项：");
                    int n = Math.Min(si.PendingOptions.Length, 8);
                    for (int i = 0; i < n; i++)
                    {
                        string opt = Ui.Shorten(si.PendingOptions[i], 80);
                        if (string.IsNullOrEmpty(opt)) continue;
                        sb.Append("\n  ").Append(i + 1).Append(". ").Append(opt);
                    }
                    if (si.PendingOptions.Length > n)
                        sb.Append("\n  …（共 ").Append(si.PendingOptions.Length).Append(" 项）");
                }

                string lp = Ui.Shorten(si.LastPrompt, 180);
                if (!string.IsNullOrEmpty(lp)) sb.Append("\n最后提问：").Append(lp);
            }

            m.Content = sb.ToString();
            return m;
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

            PushMessage m = Build(ev, s);
            m.Kind = "test";
            int level = EffectiveLevel(s);
            string time = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            string title = "[Claude] 外部通知测试";
            if (level >= 2) title += " · 修复登录问题（示例）";
            m.Title = Ui.Shorten(title, 80);

            int nl = m.Content.IndexOf('\n');
            string rest = nl >= 0 ? m.Content.Substring(nl) : "";
            m.Content = "[Claude] 外部通知测试 · " + time + rest;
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
        private const int MaxQueue = 60;
        private readonly AppSettings _settings;
        private readonly object _sync = new object();
        private readonly Queue<MonitorEvent> _queue = new Queue<MonitorEvent>();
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
            if (ev == null || ev.Session == null) return;
            lock (_sync)
            {
                if (_stop) return;
                if (_queue.Count >= MaxQueue)
                {
                    _queue.Dequeue();
                    Log.Write("push queue full, drop oldest");
                }
                _queue.Enqueue(ev);
                System.Threading.Monitor.Pulse(_sync);
            }
        }

        private void Run()
        {
            while (true)
            {
                MonitorEvent ev = null;
                lock (_sync)
                {
                    while (_queue.Count == 0 && !_stop)
                        System.Threading.Monitor.Wait(_sync);
                    if (_stop && _queue.Count == 0) return;
                    if (_queue.Count > 0) ev = _queue.Dequeue();
                }
                if (ev == null) continue;
                try { Dispatch(ev); }
                catch (Exception ex) { Log.Write("push error: " + ex.GetType().Name); }
            }
        }

        private void Dispatch(MonitorEvent ev)
        {
            AppSettings s = _settings;
            PushMessage m = PushMessageBuilder.Build(ev, s);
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
