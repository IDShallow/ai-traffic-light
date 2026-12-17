using System;
using System.Globalization;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;

namespace ClaudeTrafficLight
{
    /// <summary>
    /// 轻量 SMTP 客户端（零第三方依赖）：
    /// 465 = 隐式 SSL；587 / 其他端口 = EHLO 后按需 STARTTLS；AUTH LOGIN；UTF-8 Base64 主题与正文。
    /// </summary>
    internal static class SmtpMail
    {
        private const int TimeoutMs = 15000;

        public static string Send(string host, int port, string user, string pass, string from, string to, string subject, string body)
        {
            if (ContainsBreak(from) || ContainsBreak(to)) return "发件人/收件人地址不合法";
            TcpClient client = null;
            Stream stream = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(TimeoutMs, false))
                    return "连接 SMTP 服务器超时";
                client.EndConnect(ar);
                client.ReceiveTimeout = TimeoutMs;
                client.SendTimeout = TimeoutMs;
                stream = client.GetStream();

                if (port == 465)
                {
                    SslStream ssl = new SslStream(stream, false);
                    ssl.AuthenticateAsClient(host, null, (SslProtocols)(3072 | 768), true);
                    stream = ssl;
                }

                string greeting = ReadReply(stream);
                if (!StartsCode(greeting, 220)) return FormatReplyError("连接", greeting);

                string ehlo = SendCmd(stream, "EHLO " + LocalName());
                if (!StartsCode(ehlo, 250)) return FormatReplyError("EHLO", ehlo);

                bool tlsActive = (port == 465);
                if (!tlsActive)
                {
                    bool offerStartTls = ehlo.IndexOf("STARTTLS", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (port == 587 && !offerStartTls) return "服务器未提供 STARTTLS";
                    if (offerStartTls)
                    {
                        string r = SendCmd(stream, "STARTTLS");
                        if (!StartsCode(r, 220)) return FormatReplyError("STARTTLS", r);
                        SslStream ssl = new SslStream(stream, false);
                        ssl.AuthenticateAsClient(host, null, (SslProtocols)(3072 | 768), true);
                        stream = ssl;
                        ehlo = SendCmd(stream, "EHLO " + LocalName());
                        if (!StartsCode(ehlo, 250)) return FormatReplyError("EHLO", ehlo);
                    }
                }

                if (!string.IsNullOrEmpty(user))
                {
                    string r = SendCmd(stream, "AUTH LOGIN");
                    if (!StartsCode(r, 334)) return "SMTP 服务器不支持 AUTH LOGIN：" + Clean(r);
                    r = SendCmd(stream, Convert.ToBase64String(Encoding.UTF8.GetBytes(user)));
                    if (!StartsCode(r, 334)) return "SMTP 账号被拒绝：" + Clean(r);
                    r = SendCmd(stream, Convert.ToBase64String(Encoding.UTF8.GetBytes(pass ?? "")));
                    if (!StartsCode(r, 235)) return "SMTP 登录失败：" + Clean(r);
                }

                string r2 = SendCmd(stream, "MAIL FROM:<" + from + ">");
                if (!StartsCode(r2, 250)) return FormatReplyError("MAIL FROM", r2);

                string[] rcpts = SplitRecipients(to);
                if (rcpts.Length == 0) return "收件人为空";
                for (int i = 0; i < rcpts.Length; i++)
                {
                    string rr = SendCmd(stream, "RCPT TO:<" + rcpts[i] + ">");
                    if (!StartsCode(rr, 250) && !StartsCode(rr, 251)) return FormatReplyError("RCPT TO", rr);
                }

                string rd = SendCmd(stream, "DATA");
                if (!StartsCode(rd, 354)) return FormatReplyError("DATA", rd);

                byte[] msg = BuildMessage(from, rcpts, subject, body);
                WriteRaw(stream, msg);
                WriteRaw(stream, Encoding.ASCII.GetBytes("\r\n.\r\n"));
                string rend = ReadReply(stream);
                if (!StartsCode(rend, 250)) return FormatReplyError("发送邮件", rend);

                try { SendCmd(stream, "QUIT"); } catch { }
                return "";
            }
            catch (AuthenticationException)
            {
                return "TLS 握手失败";
            }
            catch (SocketException)
            {
                return "SMTP 连接失败";
            }
            catch (IOException ex)
            {
                return "SMTP 网络错误：" + Ui.Shorten(ex.Message, 80);
            }
            catch (Exception ex)
            {
                return "SMTP 发送失败：" + Ui.Shorten(ex.Message, 80);
            }
            finally
            {
                try { if (stream != null) stream.Dispose(); } catch { }
                try { if (client != null) client.Close(); } catch { }
            }
        }

        private static bool ContainsBreak(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0;
        }

        private static string[] SplitRecipients(string to)
        {
            string[] parts = to.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (p.Length > 0 && !ContainsBreak(p)) list.Add(p);
            }
            return list.ToArray();
        }

        private static string LocalName()
        {
            return "localhost";
        }

        private static string SendCmd(Stream stream, string line)
        {
            WriteRaw(stream, Encoding.ASCII.GetBytes(line + "\r\n"));
            return ReadReply(stream);
        }

        private static void WriteRaw(Stream stream, byte[] bytes)
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        private static string ReadReply(Stream s)
        {
            StringBuilder all = new StringBuilder();
            while (true)
            {
                string line = ReadLine(s);
                if (all.Length > 0) all.Append('\n');
                all.Append(line);
                if (line.Length < 4 || line[3] != '-') break;
            }
            return all.ToString();
        }

        private static string ReadLine(Stream s)
        {
            MemoryStream ms = new MemoryStream();
            while (true)
            {
                int b = s.ReadByte();
                if (b < 0) break;
                if (b == '\n') break;
                if (b != '\r') ms.WriteByte((byte)b);
                if (ms.Length > 8192) break;
            }
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        private static bool StartsCode(string reply, int code)
        {
            if (string.IsNullOrEmpty(reply)) return false;
            string c = code.ToString(CultureInfo.InvariantCulture);
            if (!reply.StartsWith(c, StringComparison.Ordinal)) return false;
            return reply.Length == 3 || reply[3] == ' ' || reply[3] == '-' || reply[3] == '\n';
        }

        private static string Clean(string r)
        {
            if (string.IsNullOrEmpty(r)) return "";
            return Ui.Shorten(r.Replace('\r', ' ').Replace('\n', ' '), 80);
        }

        private static string FormatReplyError(string step, string reply)
        {
            return "SMTP " + step + " 失败：" + Clean(reply);
        }

        private static byte[] BuildMessage(string from, string[] to, string subject, string body)
        {
            StringBuilder h = new StringBuilder();
            h.Append("From: <").Append(from).Append(">\r\n");
            h.Append("To: ");
            for (int i = 0; i < to.Length; i++)
            {
                if (i > 0) h.Append(", ");
                h.Append("<").Append(to[i]).Append(">");
            }
            h.Append("\r\n");
            h.Append("Subject: ").Append(EncodeHeader(subject ?? "")).Append("\r\n");
            h.Append("Date: ").Append(DateTime.UtcNow.ToString("r", CultureInfo.InvariantCulture)).Append("\r\n");
            h.Append("MIME-Version: 1.0\r\n");
            h.Append("Content-Type: text/plain; charset=UTF-8\r\n");
            h.Append("Content-Transfer-Encoding: base64\r\n\r\n");

            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(body ?? ""));
            for (int i = 0; i < b64.Length; i += 76)
                h.Append(b64.Substring(i, Math.Min(76, b64.Length - i))).Append("\r\n");

            return Encoding.ASCII.GetBytes(DotStuff(h.ToString()));
        }

        private static string DotStuff(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string[] lines = text.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.StartsWith(".", StringComparison.Ordinal)) line = "." + line;
                if (i > 0) sb.Append("\r\n");
                sb.Append(line);
            }
            return sb.ToString();
        }

        private static string EncodeHeader(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder outSb = new StringBuilder();
            StringBuilder chunk = new StringBuilder();
            int chunkBytes = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                int bytes = Encoding.UTF8.GetByteCount(new char[] { c });
                if (chunkBytes + bytes > 36 && chunk.Length > 0)
                {
                    if (outSb.Length > 0) outSb.Append("\r\n ");
                    outSb.Append("=?UTF-8?B?")
                         .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(chunk.ToString())))
                         .Append("?=");
                    chunk.Length = 0;
                    chunkBytes = 0;
                }
                chunk.Append(c);
                chunkBytes += bytes;
            }
            if (chunk.Length > 0)
            {
                if (outSb.Length > 0) outSb.Append("\r\n ");
                outSb.Append("=?UTF-8?B?")
                     .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(chunk.ToString())))
                     .Append("?=");
            }
            return outSb.ToString();
        }
    }
}
