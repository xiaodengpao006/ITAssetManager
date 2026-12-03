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
        public string ImageBadge => HasImages ? $"{ImageCount}图" : "";

        [JsonIgnore]
        public string FormattedDate => UpdatedAt.ToString("yyyy-MM-dd HH:mm");

        [JsonIgnore]
        public List<KnowledgeAttachmentItem> Attachments { get; set; } = new();

        [JsonIgnore]
        public List<KnowledgeNoteItem> Notes { get; set; } = new();

        [JsonIgnore]
        public int AttachmentCount => Attachments.Count;

        [JsonIgnore]
        public bool HasAttachments => Attachments.Count > 0;

        [JsonIgnore]
        public int NoteCount => Notes.Count;

        [JsonIgnore]
        public bool HasNotes => Notes.Count > 0;
    }

    /// <summary>
    /// 实战手册附件/脚本/工具包实体 (Payload / Attachment)
    /// </summary>
    public class KnowledgeAttachmentItem
    {
        public int AttachmentId { get; set; }
        public int ArticleId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public string UploadedBy { get; set; } = "系统管理员";
        public DateTime UploadedAt { get; set; } = DateTime.Now;

        [JsonIgnore]
        public string FormattedSize
        {
            get
            {
                if (FileSize < 1024) return $"{FileSize} B";
                if (FileSize < 1024 * 1024) return $"{FileSize / 1024.0:F1} KB";
                return $"{FileSize / (1024.0 * 1024.0):F2} MB";
            }
        }

        [JsonIgnore]
        public string FileIcon
        {
            get
            {
                string ext = System.IO.Path.GetExtension(FileName).ToLowerInvariant();
                return ext switch
                {
                    ".reg" => "REG",
                    ".bat" or ".cmd" => "BAT",
                    ".ps1" => "PS1",
                    ".zip" or ".rar" or ".7z" => "ZIP",
                    ".inf" or ".sys" or ".dll" => "SYS",
                    ".txt" or ".log" => "TXT",
                    ".pdf" => "PDF",
                    _ => "FILE"
                };
            }
        }

        [JsonIgnore]
        public string FormattedDate => UploadedAt.ToString("yyyy-MM-dd HH:mm");
    }

    /// <summary>
    /// 一线实战踩坑笔记/补充注意事项 (Field Notes & Gotchas)
    /// </summary>
    public class KnowledgeNoteItem
    {
        public int NoteId { get; set; }
        public int ArticleId { get; set; }
        public string Author { get; set; } = "现场工程师";
        public string NoteText { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [JsonIgnore]
        public string FormattedDate => CreatedAt.ToString("yyyy-MM-dd HH:mm");
    }

    /// <summary>
    /// 实战手册版本修订历史记录 (Revision History & Audit Trail)
    /// </summary>
    public class KnowledgeRevisionItem
    {
        public int RevisionId { get; set; }
        public int ArticleId { get; set; }
        public int RevisionNo { get; set; }
        public string Title { get; set; } = string.Empty;
        public string StepsJson { get; set; } = "[]";
        public string ChangeSummary { get; set; } = string.Empty;
        public string ModifiedBy { get; set; } = "系统管理员";
        public DateTime ModifiedAt { get; set; } = DateTime.Now;

        [JsonIgnore]
        public string FormattedDate => ModifiedAt.ToString("yyyy-MM-dd HH:mm");

        [JsonIgnore]
        public int StepCount
        {
            get
            {
                try
                {
                    var list = JsonSerializer.Deserialize<List<KnowledgeStepItem>>(StepsJson);
                    return list?.Count ?? 0;
                }
                catch { return 0; }
            }
        }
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
