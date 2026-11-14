using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ITAssetManager
{
    /// <summary>
    /// IT 运维实战手册 / SOP 指南 / 故障排查手册实体
    /// 承载现场实施、部署、安装、排错图文并茂的标准化知识资产
    /// </summary>
    public class KnowledgeArticle
    {
        public int ArticleId { get; set; }
        public string ArticleCode { get; set; } = string.Empty; // 如 SOP-2026-001
        public string Title { get; set; } = string.Empty; // 手册标题
        public string Category { get; set; } = "系统部署"; // 系统部署 / 软件安装 / 网络服务 / 硬件服务器 / 疑难排错
        public string TargetEnvironment { get; set; } = string.Empty; // 适用系统或机型环境，如 Win11 / CentOS / Dell R750
        public string Keywords { get; set; } = string.Empty; // 标签，如 #打印机 #0x0000011b #注册表
        public string Summary { get; set; } = string.Empty; // 故障背景或概要
        public string StepsJson { get; set; } = "[]"; // 步骤 JSON
        public int ViewCount { get; set; }
        public string Author { get; set; } = "系统管理员";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        private List<KnowledgeStepItem>? _steps;

        [JsonIgnore]
        public List<KnowledgeStepItem> Steps
        {
            get
            {
                if (_steps == null)
                {
                    try
                    {
                        _steps = !string.IsNullOrWhiteSpace(StepsJson)
                            ? JsonSerializer.Deserialize<List<KnowledgeStepItem>>(StepsJson) ?? new List<KnowledgeStepItem>()
                            : new List<KnowledgeStepItem>();
                    }
                    catch
                    {
                        _steps = new List<KnowledgeStepItem>();
                    }
                }
                return _steps;
            }
            set
            {
                _steps = value ?? new List<KnowledgeStepItem>();
                SyncStepsJson();
            }
        }

        public void SyncStepsJson()
        {
            if (_steps != null)
            {
                StepsJson = JsonSerializer.Serialize(_steps);
            }
        }

        [JsonIgnore]
        public int StepCount => Steps.Count;

        [JsonIgnore]
        public int ImageCount => Steps.Count(s => !string.IsNullOrEmpty(s.ImageBase64));

        [JsonIgnore]
        public bool HasImages => ImageCount > 0;

        [JsonIgnore]
        public string ImageBadge => HasImages ? $"📷 {ImageCount}图" : "";

        [JsonIgnore]
        public string FormattedDate => UpdatedAt.ToString("yyyy-MM-dd HH:mm");
    }

    /// <summary>
    /// 实战手册分步项（含详细操作说明、备忘指令、避坑提示、截图）
    /// </summary>
    public class KnowledgeStepItem
    {
        public int StepNo { get; set; } = 1;
        public string Title { get; set; } = string.Empty; // 步骤简述（如：修改注册表鉴权参数）
        public string Description { get; set; } = string.Empty; // 详细操作指引
        public string Command { get; set; } = string.Empty; // 可执行指令/路径/注册表
        public string WarningNotice { get; set; } = string.Empty; // 避坑提示（如：修改后需重启 Print Spooler）
        public string ImageBase64 { get; set; } = string.Empty; // 高清压缩截图 (Base64 JPEG/PNG)

        [JsonIgnore]
        public bool HasCommand => !string.IsNullOrWhiteSpace(Command);

        [JsonIgnore]
        public bool HasWarning => !string.IsNullOrWhiteSpace(WarningNotice);

        [JsonIgnore]
        public bool HasImage => !string.IsNullOrWhiteSpace(ImageBase64);
    }
}
