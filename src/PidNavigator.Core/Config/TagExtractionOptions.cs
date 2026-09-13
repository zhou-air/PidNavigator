using System;
using System.IO;
using System.Text.RegularExpressions;

namespace PidNavigator.Core.Config
{
    /// <summary>
    /// 定位 config 目录。优先取插件所在目录下的 config 子目录；
    /// 找不到时从基目录向上回溯，便于在源码目录里直接跑自测程序。
    /// </summary>
    public static class ConfigLocator
    {
        private static readonly Lazy<string> ResolvedDirectory = new Lazy<string>(Resolve);

        public static string ConfigDirectory
        {
            get { return ResolvedDirectory.Value; }
        }

        public static string PidExtractionPath
        {
            get { return Path.Combine(ConfigDirectory, "pid_extraction.json"); }
        }

        public static string TagRulesPath
        {
            get { return Path.Combine(ConfigDirectory, "tag_rules.json"); }
        }

        private static string Resolve()
        {
            // 第一优先：插件程序集所在目录。AutoCAD 里 BaseDirectory 是 AutoCAD 安装目录，
            // 靠 BaseDirectory 找不到 config，必须用程序集自身位置。
            try
            {
                var assemblyLocation = typeof(ConfigLocator).Assembly.Location;
                if (!string.IsNullOrWhiteSpace(assemblyLocation))
                {
                    var assemblyConfig = Path.Combine(Path.GetDirectoryName(assemblyLocation), "config");
                    if (File.Exists(Path.Combine(assemblyConfig, "pid_extraction.json")))
                    {
                        return assemblyConfig;
                    }
                }
            }
            catch
            {
                // 单文件/内存加载场景下 Location 可能为空，继续走后面的兜底。
            }

            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var candidate = Path.Combine(baseDirectory, "config");
            if (File.Exists(Path.Combine(candidate, "pid_extraction.json")))
            {
                return candidate;
            }

            var directory = new DirectoryInfo(baseDirectory);
            for (var depth = 0; depth < 6 && directory != null; depth++)
            {
                candidate = Path.Combine(directory.FullName, "config");
                if (File.Exists(Path.Combine(candidate, "pid_extraction.json")))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            return Path.Combine(baseDirectory, "config");
        }
    }

    /// <summary>
    /// 一次性装配"标准化配置 + 识别规则 + 识别器链"。
    /// 扫描、UI、导航都只依赖这个对象，规则改动不会外溢。
    /// </summary>
    public sealed class TagExtractionOptions
    {
        public PidExtractionConfig Pid { get; private set; }
        public TagRuleConfig Rules { get; private set; }
        public Recognition.TagRecognizerSet Recognizers { get; private set; }

        /// <summary>配置文件是否成功加载（false = 用了内置兜底规则）。</summary>
        public bool LoadedFromConfigFile { get; private set; }
        public string ConfigDirectory { get; private set; }

        public static TagExtractionOptions LoadDefault()
        {
            return Load(ConfigLocator.ConfigDirectory);
        }

        public static TagExtractionOptions Load(string configDirectory)
        {
            var options = new TagExtractionOptions { ConfigDirectory = configDirectory };
            var loaded = true;

            var pidPath = Path.Combine(configDirectory, "pid_extraction.json");
            try
            {
                options.Pid = PidExtractionConfig.Load(pidPath);
            }
            catch
            {
                options.Pid = PidExtractionConfig.CreateDefault();
                loaded = false;
            }

            var rulePath = Path.Combine(configDirectory, "tag_rules.json");
            options.Rules = TagRuleConfig.LoadOrDefault(rulePath);
            if (!File.Exists(rulePath))
            {
                loaded = false;
            }

            options.LoadedFromConfigFile = loaded;
            options.Recognizers = Recognition.TagRecognizerSet.Create(options.Pid, options.Rules);
            return options;
        }
    }
}
