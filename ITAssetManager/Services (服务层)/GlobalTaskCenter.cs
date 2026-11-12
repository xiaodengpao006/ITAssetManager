using System;

namespace ITAssetManager
{
    /// <summary>
    /// 全局后台任务进度信息
    /// </summary>
    public class GlobalTaskProgressInfo
    {
        public string TaskId { get; set; } = string.Empty;
        public string TaskName { get; set; } = string.Empty;
        public int Current { get; set; }
        public int Total { get; set; }
        public double ProgressPercent => Total > 0 ? Math.Round((double)Current * 100 / Total, 1) : 0;
        public string CurrentItem { get; set; } = string.Empty;
        public string TargetWorkbench { get; set; } = string.Empty; // 如 "discovery", "usbAudit", "inventory"
        public bool IsRunning { get; set; } = true;
    }

    /// <summary>
    /// 全局后台任务完成通知信息
    /// </summary>
    public class GlobalTaskCompletedInfo
    {
        public string TaskId { get; set; } = string.Empty;
        public string TaskName { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public bool IsWarning { get; set; }
        public string TargetWorkbench { get; set; } = string.Empty;
    }

    /// <summary>
    /// 全局后台长耗时任务中心（单例）
    /// 跨 SPA 工作台共享任务状态，支持雷达网段扫描、批量导出、周期性盘点等后台异步任务的统一进度反馈与完成通知
    /// </summary>
    public class GlobalTaskCenter
    {
        private static readonly Lazy<GlobalTaskCenter> _instance = new(() => new GlobalTaskCenter());
        public static GlobalTaskCenter Instance => _instance.Value;

        public event Action<GlobalTaskProgressInfo>? OnProgress;
        public event Action<GlobalTaskCompletedInfo>? OnCompleted;

        public GlobalTaskProgressInfo? CurrentActiveTask { get; private set; }

        public void ReportProgress(string taskId, string taskName, int current, int total, string currentItem, string targetWorkbench = "")
        {
            var info = new GlobalTaskProgressInfo
            {
                TaskId = taskId,
                TaskName = taskName,
                Current = current,
                Total = total,
                CurrentItem = currentItem,
                TargetWorkbench = targetWorkbench,
                IsRunning = true
            };
            CurrentActiveTask = info;
            OnProgress?.Invoke(info);
        }

        public void CompleteTask(string taskId, string taskName, string summary, bool isWarning = false, string targetWorkbench = "")
        {
            if (CurrentActiveTask?.TaskId == taskId)
            {
                CurrentActiveTask.IsRunning = false;
            }
            OnCompleted?.Invoke(new GlobalTaskCompletedInfo
            {
                TaskId = taskId,
                TaskName = taskName,
                Summary = summary,
                IsWarning = isWarning,
                TargetWorkbench = targetWorkbench
            });
        }
    }
}
