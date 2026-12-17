using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ClaudeTrafficLight
{
    /// <summary>配置导出 / 导入（跨电脑搬运设置）。导入只覆盖可移植设置，保留本机窗口位置等状态。</summary>
    internal static class ConfigIO
    {
        public const int SchemaVersion = 1;

        public static string ExportText(AppSettings s)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["app"] = "ClaudeTrafficLight";
            root["schema"] = SchemaVersion;
            root["appVersion"] = AppInfo.Version;
            root["exportedAt"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            root["settings"] = s.ToDictionary(false);
            return Json.Pretty(root);
        }

        public static AppSettings Parse(string text, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
            {
                error = "配置文件为空";
                return null;
            }
            Dictionary<string, object> root = Json.ParseObject(text);
            if (root == null)
            {
                error = "不是合法的 JSON 配置文件";
                return null;
            }

            int schema = (int)Json.Long(root, "schema", 0);
            string app = Json.Str(root, "app");
            Dictionary<string, object> settingsDict = Json.Map(root, "settings");
            if (root.ContainsKey("schema") || root.ContainsKey("app"))
            {
                if (schema > SchemaVersion)
                {
                    error = "配置文件版本过新（schema=" + schema + "），请先升级程序";
                    return null;
                }
                if (!string.IsNullOrEmpty(app) && app != "ClaudeTrafficLight")
                {
                    error = "这不是本程序的配置文件";
                    return null;
                }
            }
            if (settingsDict == null) settingsDict = root;
            if (!HasAnySettingKey(settingsDict))
            {
                error = "配置文件里没有找到设置项";
                return null;
            }

            AppSettings s = new AppSettings();
            s.ApplyDictionary(settingsDict);
            return s;
        }

        private static bool HasAnySettingKey(Dictionary<string, object> d)
        {
            if (d == null) return false;
            string[] keys = new string[]
            {
                "externalNotify", "notify", "feishuEnabled", "qmsgEnabled", "smtpEnabled",
                "showHostInNotify", "privacyMode", "topMost"
            };
            for (int i = 0; i < keys.Length; i++)
                if (d.ContainsKey(keys[i])) return true;
            return false;
        }

        /// <summary>导入前备份当前 settings.json；返回备份路径（没有原文件或失败返回空串）。</summary>
        public static string BackupCurrent()
        {
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return "";
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string path = Paths.SettingsFile + ".bak-" + stamp;
                File.Copy(Paths.SettingsFile, path, true);
                return path;
            }
            catch
            {
                return "";
            }
        }
    }
}
