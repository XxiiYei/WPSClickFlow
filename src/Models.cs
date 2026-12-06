using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WPSClickFlow
{
    public enum ActionType
    {
        Normal = 0,
        Copy = 1,
        Paste = 2,
        Cut = 3,
        PasteValues = 4,
        Delete = 5,
        Undo = 6,
        Enter = 7,
        CustomHotkey = 8,
        FixedText = 9
    }

    public enum TargetScope
    {
        WpsOnly = 0,
        WpsAndExcel = 1,
        Global = 2
    }

    public class ActionMetadata
    {
        public ActionType Type { get; set; }
        public string DisplayName { get; set; }
        public string ShortLabel { get; set; }
        public string PrimaryColorHex { get; set; }
        public string SecondaryColorHex { get; set; }
        public string Description { get; set; }
        public bool NeedsParam { get; set; }
        public string ParamHint { get; set; }

        public ActionMetadata(
            ActionType type,
            string displayName,
            string shortLabel,
            string primaryColorHex,
            string secondaryColorHex,
            string description,
            bool needsParam,
            string paramHint)
        {
            Type = type;
            DisplayName = displayName;
            ShortLabel = shortLabel;
            PrimaryColorHex = primaryColorHex;
            SecondaryColorHex = secondaryColorHex;
            Description = description;
            NeedsParam = needsParam;
            ParamHint = paramHint;
        }
    }

    public static class ActionCatalog
    {
        private static readonly List<ActionMetadata> _items = new List<ActionMetadata>
        {
            new ActionMetadata(ActionType.Normal,       "正常鼠标",         "正常",   "#64748B", "#475569", "仅正常点击，不附加按键操作", false, ""),
            new ActionMetadata(ActionType.Copy,         "复制 (Ctrl+C)",    "复制",   "#2563EB", "#1D4ED8", "选中单元格后执行复制", false, ""),
            new ActionMetadata(ActionType.Paste,        "粘贴 (Ctrl+V)",    "粘贴",   "#059669", "#047857", "选中单元格后执行普通粘贴", false, ""),
            new ActionMetadata(ActionType.Cut,          "剪切 (Ctrl+X)",    "剪切",   "#D97706", "#B45309", "选中单元格后执行剪切", false, ""),
            new ActionMetadata(ActionType.PasteValues,  "粘贴纯数值",       "纯数值", "#0D9488", "#0F766E", "去除公式与格式，仅粘贴纯数值/文本", false, ""),
            new ActionMetadata(ActionType.Delete,       "清空内容 (Del)",   "清空",   "#E11D48", "#BE123C", "选中单元格后按 Delete 清空内容", false, ""),
            new ActionMetadata(ActionType.Undo,         "撤销 (Ctrl+Z)",    "撤销",   "#EA580C", "#C2410C", "执行撤销操作", false, ""),
            new ActionMetadata(ActionType.Enter,        "回车确认 (Enter)", "回车",   "#4F46E5", "#4338CA", "选中后按下回车键", false, ""),
            new ActionMetadata(ActionType.CustomHotkey, "自定义快捷键",     "快捷键", "#7C3AED", "#6D28D9", "按下自定义的任意组合快捷键", true,  "例如: Ctrl+Shift+V 或 F2"),
            new ActionMetadata(ActionType.FixedText,    "输入固定文本",     "文本",   "#0284C7", "#0369A1", "点击后自动填入预设文本内容", true,  "输入要自动填入的固定文本")
        };

        private static readonly Dictionary<ActionType, ActionMetadata> _map = BuildMap();

        private static Dictionary<ActionType, ActionMetadata> BuildMap()
        {
            var dict = new Dictionary<ActionType, ActionMetadata>();
            foreach (var item in _items)
            {
                dict[item.Type] = item;
            }
            return dict;
        }

        public static List<ActionMetadata> All
        {
            get { return _items; }
        }

        public static ActionMetadata Get(ActionType type)
        {
            ActionMetadata meta;
            if (_map.TryGetValue(type, out meta))
            {
                return meta;
            }
            return _items[0];
        }
    }

    public class ClickStep
    {
        public int Action { get; set; }
        public string Param { get; set; }
        public string CustomLabel { get; set; }

        public ClickStep()
        {
            Action = (int)ActionType.Normal;
            Param = "";
            CustomLabel = "";
        }

        public ClickStep(ActionType type, string param, string customLabel)
        {
            Action = (int)type;
            Param = param ?? "";
            CustomLabel = customLabel ?? "";
        }

        [ScriptIgnore]
        public ActionType ActionEnum
        {
            get
            {
                if (Enum.IsDefined(typeof(ActionType), Action))
                {
                    return (ActionType)Action;
                }
                return ActionType.Normal;
            }
            set { Action = (int)value; }
        }

        public string GetBallLabel()
        {
            if (!string.IsNullOrWhiteSpace(CustomLabel))
            {
                string trimmed = CustomLabel.Trim();
                return trimmed.Length > 4 ? trimmed.Substring(0, 4) : trimmed;
            }
            ActionType t = ActionEnum;
            if (t == ActionType.CustomHotkey && !string.IsNullOrWhiteSpace(Param))
            {
                string p = Param.Trim().Replace("Ctrl+", "C+").Replace("Shift+", "S+").Replace("Alt+", "A+");
                return p.Length > 5 ? p.Substring(0, 5) : p;
            }
            if (t == ActionType.FixedText && !string.IsNullOrWhiteSpace(Param))
            {
                string p = Param.Trim();
                return p.Length > 4 ? p.Substring(0, 4) : p;
            }
            return ActionCatalog.Get(t).ShortLabel;
        }

        public string GetFullSummary()
        {
            ActionMetadata meta = ActionCatalog.Get(ActionEnum);
            if (!string.IsNullOrWhiteSpace(Param) && meta.NeedsParam)
            {
                return string.Format("{0} [{1}]", meta.DisplayName, Param.Trim());
            }
            return meta.DisplayName;
        }

        public ClickStep Clone()
        {
            return new ClickStep(ActionEnum, Param, CustomLabel);
        }
    }

    public class SequencePreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Loop { get; set; }
        public List<ClickStep> Steps { get; set; }

        public SequencePreset()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "新建方案";
            Loop = true;
            Steps = new List<ClickStep>();
        }

        public SequencePreset Clone(string newName)
        {
            var copy = new SequencePreset();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Name = newName;
            copy.Loop = Loop;
            copy.Steps = new List<ClickStep>();
            if (Steps != null)
            {
                foreach (var s in Steps)
                {
                    copy.Steps.Add(s.Clone());
                }
            }
            return copy;
        }
    }

    public class AppConfig
    {
        public List<SequencePreset> Presets { get; set; }
        public string ActivePresetId { get; set; }
        public int Scope { get; set; }
        public int ActionDelayMs { get; set; }

        public bool EnableToggleHotkey { get; set; }
        public string ToggleHotkey { get; set; }
        public bool EnableResetHotkey { get; set; }
        public string ResetHotkey { get; set; }

        public bool ShowCursorBadge { get; set; }
        public double BallSize { get; set; }
        public double BallOpacity { get; set; }
        public double BallLeft { get; set; }
        public double BallTop { get; set; }

        public AppConfig()
        {
            Presets = new List<SequencePreset>();
            ActivePresetId = "";
            Scope = (int)TargetScope.WpsOnly;
            ActionDelayMs = 45;
            EnableToggleHotkey = true;
            ToggleHotkey = "F8";
            EnableResetHotkey = true;
            ResetHotkey = "Esc";
            ShowCursorBadge = false;
            BallSize = 70;
            BallOpacity = 0.94;
            BallLeft = -1;
            BallTop = -1;
        }

        [ScriptIgnore]
        public TargetScope ScopeEnum
        {
            get
            {
                if (Enum.IsDefined(typeof(TargetScope), Scope))
                {
                    return (TargetScope)Scope;
                }
                return TargetScope.WpsOnly;
            }
            set { Scope = (int)value; }
        }

        public SequencePreset GetActivePreset()
        {
            if (Presets == null || Presets.Count == 0)
            {
                Presets = CreateDefaultPresets();
            }
            foreach (var p in Presets)
            {
                if (p.Id == ActivePresetId)
                {
                    return p;
                }
            }
            ActivePresetId = Presets[0].Id;
            return Presets[0];
        }

        public static List<SequencePreset> CreateDefaultPresets()
        {
            var list = new List<SequencePreset>();

            var p1 = new SequencePreset();
            p1.Name = "复制-正常-粘贴-正常 (循环)";
            p1.Loop = true;
            p1.Steps = new List<ClickStep>
            {
                new ClickStep(ActionType.Copy, "", ""),
                new ClickStep(ActionType.Normal, "", ""),
                new ClickStep(ActionType.Paste, "", ""),
                new ClickStep(ActionType.Normal, "", "")
            };
            list.Add(p1);

            var p2 = new SequencePreset();
            p2.Name = "快速连续复制粘贴 (循环)";
            p2.Loop = true;
            p2.Steps = new List<ClickStep>
            {
                new ClickStep(ActionType.Copy, "", ""),
                new ClickStep(ActionType.Paste, "", "")
            };
            list.Add(p2);

            var p3 = new SequencePreset();
            p3.Name = "复制并粘贴纯数值 (循环)";
            p3.Loop = true;
            p3.Steps = new List<ClickStep>
            {
                new ClickStep(ActionType.Copy, "", ""),
                new ClickStep(ActionType.PasteValues, "", "")
            };
            list.Add(p3);

            var p4 = new SequencePreset();
            p4.Name = "单次剪切搬运 (非循环)";
            p4.Loop = false;
            p4.Steps = new List<ClickStep>
            {
                new ClickStep(ActionType.Cut, "", ""),
                new ClickStep(ActionType.Paste, "", "")
            };
            list.Add(p4);

            return list;
        }
    }

    public static class ConfigStore
    {
        private static string _configPath;

        public static string ConfigPath
        {
            get
            {
                if (string.IsNullOrEmpty(_configPath))
                {
                    _configPath = ResolveConfigPath();
                }
                return _configPath;
            }
        }

        private static string ResolveConfigPath()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory).TrimEnd('\\', '/');
                if (!string.Equals(exeDir, desktopDir, StringComparison.OrdinalIgnoreCase))
                {
                    string portablePath = Path.Combine(exeDir, "WPSClickFlow.config.json");
                    string probePath = Path.Combine(exeDir, ".write_test_" + Guid.NewGuid().ToString("N"));
                    File.WriteAllText(probePath, "ok");
                    File.Delete(probePath);
                    return portablePath;
                }
            }
            catch
            {
                // Fall back to AppData
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "WPSClickFlow");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return Path.Combine(dir, "config.json");
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 4 * 1024 * 1024;
                    var cfg = ser.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        Sanitize(cfg);
                        return cfg;
                    }
                }
            }
            catch
            {
                // Fall back to defaults on corrupted config
            }

            var fresh = new AppConfig();
            fresh.Presets = AppConfig.CreateDefaultPresets();
            fresh.ActivePresetId = fresh.Presets[0].Id;
            Save(fresh);
            return fresh;
        }

        private static void Sanitize(AppConfig cfg)
        {
            if (cfg.Presets == null || cfg.Presets.Count == 0)
            {
                cfg.Presets = AppConfig.CreateDefaultPresets();
            }
            foreach (var p in cfg.Presets)
            {
                if (string.IsNullOrEmpty(p.Id))
                {
                    p.Id = Guid.NewGuid().ToString("N");
                }
                if (string.IsNullOrWhiteSpace(p.Name))
                {
                    p.Name = "未命名方案";
                }
                if (p.Steps == null || p.Steps.Count == 0)
                {
                    p.Steps = new List<ClickStep> { new ClickStep(ActionType.Normal, "", "") };
                }
            }
            if (cfg.ActionDelayMs < 15) cfg.ActionDelayMs = 15;
            if (cfg.ActionDelayMs > 500) cfg.ActionDelayMs = 500;
            if (cfg.BallSize < 52) cfg.BallSize = 52;
            if (cfg.BallSize > 100) cfg.BallSize = 100;
            if (cfg.BallOpacity < 0.4) cfg.BallOpacity = 0.4;
            if (cfg.BallOpacity > 1.0) cfg.BallOpacity = 1.0;
            if (string.IsNullOrWhiteSpace(cfg.ToggleHotkey)) cfg.ToggleHotkey = "F8";
            if (string.IsNullOrWhiteSpace(cfg.ResetHotkey)) cfg.ResetHotkey = "Esc";
            cfg.GetActivePreset();
        }

        public static void Save(AppConfig cfg)
        {
            try
            {
                var ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 4 * 1024 * 1024;
                string json = ser.Serialize(cfg);
                string tempPath = ConfigPath + ".tmp";
                File.WriteAllText(tempPath, json, Encoding.UTF8);
                if (File.Exists(ConfigPath))
                {
                    File.Delete(ConfigPath);
                }
                File.Move(tempPath, ConfigPath);
            }
            catch
            {
                // Ignore transient file I/O errors
            }
        }
    }
}
