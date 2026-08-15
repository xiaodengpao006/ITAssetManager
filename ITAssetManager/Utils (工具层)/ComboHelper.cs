using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    /// <summary>
    /// 下拉框统一数据源辅助：所有下拉框都从数据库动态加载（与主界面筛选口径一致），失败时兜底常用选项
    /// </summary>
    public static class ComboHelper
    {
        /// <summary>
        /// 将指定列的去重值加载进下拉框。已包含的项不重复添加，失败时使用 fallback。
        /// </summary>
        public static async Task LoadOptionsAsync(ComboBox combo, string column, string[] fallback)
        {
            try
            {
                DataTable dt = await Task.Run(() => new AssetRepository().GetDistinctOptions(column));
                if (dt != null && dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        string? val = row["OptionValue"]?.ToString();
                        if (string.IsNullOrWhiteSpace(val)) continue;
                        if (!combo.Items.Contains(val))
                        {
                            combo.Items.Add(val);
                        }
                    }
                    return;
                }
            }
            catch
            {
                // 忽略数据库异常，走兜底选项
            }

            foreach (string item in fallback)
            {
                if (!combo.Items.Contains(item))
                {
                    combo.Items.Add(item);
                }
            }
        }
    }
}