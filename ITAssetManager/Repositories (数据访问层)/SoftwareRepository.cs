using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 资产软件清单数据访问层（Assets_Software 表）
    /// </summary>
    public class SoftwareRepository
    {
        /// <summary>
        /// 查询某资产的已入库软件清单
        /// </summary>
        public async Task<List<SoftwareInfo>> GetSoftwareBySwNoAsync(string swNo)
        {
            System.Data.DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT Display_Name, Display_Version, Publisher
                  FROM Assets_Software
                  WHERE SW_No = @swNo
                  ORDER BY Display_Name",
                new SqlParameter("@swNo", swNo));

            List<SoftwareInfo> list = new List<SoftwareInfo>();
            if (dt == null) return list;

            foreach (System.Data.DataRow row in dt.Rows)
            {
                list.Add(new SoftwareInfo
                {
                    DisplayName = row["Display_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }
    }
}
