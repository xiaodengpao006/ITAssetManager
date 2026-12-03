using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// IT 资产领用/交接/退库/借调标准确认单生成器 (A4 打印友好 HTML 与法律责任凭单)
    /// </summary>
    public static class AssetHandoverDocumentGenerator
    {
        /// <summary>
        /// 生成单台或多台资产的标准流转交接单 HTML，返回本地临时文件路径供打印或预览
        /// </summary>
        public static string GenerateHandoverDocument(
            List<Asset> assets,
            string docType = "领用", // 领用 / 退库 / 交接 / 借调
            string? recipientName = null,
            string? department = null,
            string? operatorName = null,
            string? remark = null,
            List<ConsumableLog>? upgradedParts = null,
            UsbRiskAssessment? usbRisk = null)
        {
            if (assets == null || assets.Count == 0)
                throw new ArgumentException("资产列表不能为空");

            var first = assets[0];
            string recipient = !string.IsNullOrWhiteSpace(recipientName) ? recipientName : (first.OwnerName ?? "未指定");
            string dept = !string.IsNullOrWhiteSpace(department) ? department : (first.Department ?? "未指定");
            string op = !string.IsNullOrWhiteSpace(operatorName) ? operatorName : (CurrentUser.RealName ?? "IT管理员");
            string docNo = $"HD-{DateTime.Now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
            string dateStr = DateTime.Now.ToString("yyyy 年 MM 月 dd 日");

            string title = docType switch
            {
                "退库" => "IT 资产归还与退库移交确认单",
                "交接" => "IT 资产内部岗位调拨交接确认单",
                "借调" => "IT 研发与测试设备临时借调登记单",
                _ => "IT 办公终端与资产领用确认单"
            };

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("  <meta charset=\"UTF-8\">");
            sb.AppendLine("  <meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">");
            sb.AppendLine($"  <title>{title} - {docNo}</title>");
            sb.AppendLine("  <style>");
            sb.AppendLine("    @page { size: A4 portrait; margin: 15mm; }");
            sb.AppendLine("    * { box-sizing: border-box; margin: 0; padding: 0; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'Microsoft YaHei', 'SimSun', sans-serif; }");
            sb.AppendLine("    body { background: #f1f5f9; color: #0f172a; padding: 20px; }");
            sb.AppendLine("    .no-print { position: fixed; top: 15px; right: 20px; z-index: 1000; background: #ffffff; padding: 10px 18px; border-radius: 8px; box-shadow: 0 4px 15px rgba(0,0,0,0.15); display: flex; gap: 10px; align-items: center; border: 1px solid #cbd5e1; }");
            sb.AppendLine("    .btn { padding: 8px 16px; border: none; border-radius: 6px; font-size: 14px; font-weight: 600; cursor: pointer; transition: 0.15s; }");
            sb.AppendLine("    .btn-print { background: #2563eb; color: #ffffff; }");
            sb.AppendLine("    .btn-print:hover { background: #1d4ed8; }");
            sb.AppendLine("    .btn-save { background: #10b981; color: #ffffff; }");
            sb.AppendLine("    .page { width: 210mm; min-height: 297mm; padding: 20mm; margin: 0 auto; background: #ffffff; box-shadow: 0 2px 10px rgba(0,0,0,0.06); position: relative; }");
            sb.AppendLine("    .doc-header { text-align: center; border-bottom: 2px solid #0f172a; padding-bottom: 12px; margin-bottom: 20px; }");
            sb.AppendLine("    .company-title { font-size: 16px; color: #64748b; letter-spacing: 2px; text-transform: uppercase; margin-bottom: 4px; }");
            sb.AppendLine("    .main-title { font-size: 24px; font-weight: 800; color: #0f172a; letter-spacing: 3px; }");
            sb.AppendLine("    .doc-meta { display: flex; justify-content: space-between; font-size: 13px; color: #475569; margin-top: 10px; }");
            sb.AppendLine("    .info-grid { display: grid; grid-template-columns: repeat(2, 1fr); gap: 10px 20px; background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px; font-size: 14px; }");
            sb.AppendLine("    .info-item { display: flex; }");
            sb.AppendLine("    .info-label { font-weight: 600; color: #475569; width: 100px; }");
            sb.AppendLine("    .info-value { color: #0f172a; flex: 1; font-weight: 500; }");
            sb.AppendLine("    h3 { font-size: 15px; font-weight: 700; color: #1e293b; margin-bottom: 8px; border-left: 4px solid #2563eb; padding-left: 8px; }");
            sb.AppendLine("    table.asset-table { width: 100%; border-collapse: collapse; margin-bottom: 20px; font-size: 12.5px; }");
            sb.AppendLine("    table.asset-table th, table.asset-table td { border: 1px solid #cbd5e1; padding: 7px 10px; text-align: left; vertical-align: middle; }");
            sb.AppendLine("    table.asset-table th { background: #f1f5f9; font-weight: 700; color: #334155; }");
            sb.AppendLine("    .terms-box { border: 1px solid #e2e8f0; background: #fafafa; border-radius: 6px; padding: 12px 14px; font-size: 12px; color: #475569; line-height: 1.6; margin-bottom: 30px; }");
            sb.AppendLine("    .terms-box ol { padding-left: 18px; }");
            sb.AppendLine("    .sign-area { display: grid; grid-template-columns: repeat(3, 1fr); gap: 20px; margin-top: 25px; font-size: 13.5px; }");
            sb.AppendLine("    .sign-box { border: 1px dashed #cbd5e1; border-radius: 6px; padding: 14px 12px; height: 120px; display: flex; flex-direction: column; justify-content: space-between; background: #fcfcfc; }");
            sb.AppendLine("    .sign-line { border-bottom: 1px solid #94a3b8; width: 100%; margin-top: 20px; }");
            sb.AppendLine("    .footer-note { text-align: center; font-size: 11px; color: #94a3b8; margin-top: 25px; border-top: 1px solid #e2e8f0; padding-top: 8px; }");
            sb.AppendLine("    @media print {");
            sb.AppendLine("      body { background: #ffffff; padding: 0; }");
            sb.AppendLine("      .no-print { display: none !important; }");
            sb.AppendLine("      .page { box-shadow: none; padding: 0; width: 100%; min-height: auto; }");
            sb.AppendLine("    }");
            sb.AppendLine("  </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");

            // 悬浮工具条（打印时自动隐藏）
            sb.AppendLine("  <div class=\"no-print\">");
            sb.AppendLine("    <span style=\"font-size:13px;color:#64748b;\">已生成标准 A4 确认单：</span>");
            sb.AppendLine("    <button class=\"btn btn-print\" onclick=\"window.print()\">🖨️ 立即打印 (Ctrl+P)</button>");
            sb.AppendLine("  </div>");

            static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);

            // A4 页面主体
            sb.AppendLine("  <div class=\"page\">");
            sb.AppendLine("    <div class=\"doc-header\">");
            sb.AppendLine("      <div class=\"company-title\">企业 IT 资产与信息技术运维管理中心</div>");
            sb.AppendLine($"      <div class=\"main-title\">{H(title)}</div>");
            sb.AppendLine("      <div class=\"doc-meta\">");
            sb.AppendLine($"        <span>单据编号：<strong>{H(docNo)}</strong></span>");
            sb.AppendLine($"        <span>签署日期：{H(dateStr)}</span>");
            sb.AppendLine($"        <span>经办人：{H(op)}</span>");
            sb.AppendLine("      </div>");
            sb.AppendLine("    </div>");

            // 人员与流转信息
            sb.AppendLine("    <div class=\"info-grid\">");
            sb.AppendLine($"      <div class=\"info-item\"><span class=\"info-label\">{(docType == "退库" ? "退库员工" : "领用/使用人")}：</span><span class=\"info-value\">{H(recipient)}</span></div>");
            sb.AppendLine($"      <div class=\"info-item\"><span class=\"info-label\">所属部门：</span><span class=\"info-value\">{H(dept)}</span></div>");
            sb.AppendLine($"      <div class=\"info-item\"><span class=\"info-label\">所在厂区/工位：</span><span class=\"info-value\">{H(first.Site ?? "总部")} {H(first.Floor ?? "")}</span></div>");
            sb.AppendLine($"      <div class=\"info-item\"><span class=\"info-label\">流转类型：</span><span class=\"info-value\" style=\"color:#2563eb;font-weight:700;\">{H(docType)}</span></div>");
            if (!string.IsNullOrWhiteSpace(remark))
            {
                sb.AppendLine($"      <div class=\"info-item\" style=\"grid-column: span 2;\"><span class=\"info-label\">流转事由/备注：</span><span class=\"info-value\">{H(remark)}</span></div>");
            }
            sb.AppendLine("    </div>");

            // 资产硬件清单表
            sb.AppendLine("    <h3>设备与硬件配置明细清单</h3>");
            sb.AppendLine("    <table class=\"asset-table\">");
            sb.AppendLine("      <thead>");
            sb.AppendLine("        <tr>");
            sb.AppendLine("          <th style=\"width:35px;\">#</th>");
            sb.AppendLine("          <th style=\"width:100px;\">资产编号</th>");
            sb.AppendLine("          <th style=\"width:80px;\">设备类型</th>");
            sb.AppendLine("          <th>品牌与型号</th>");
            sb.AppendLine("          <th>核心硬件规格 (CPU / 内存 / 硬盘)</th>");
            sb.AppendLine("          <th style=\"width:110px;\">序列号 (S/N)</th>");
            sb.AppendLine("          <th style=\"width:60px;\">成色</th>");
            sb.AppendLine("        </tr>");
            sb.AppendLine("      </thead>");
            sb.AppendLine("      <tbody>");

            for (int i = 0; i < assets.Count; i++)
            {
                var a = assets[i];
                string spec = $"{a.Processor ?? "—"} / {a.RAM ?? "—"} / {a.HardDisk ?? "—"}";
                sb.AppendLine("        <tr>");
                sb.AppendLine($"          <td style=\"text-align:center;\">{i + 1}</td>");
                sb.AppendLine($"          <td style=\"font-weight:700;\">{H(a.SwNo)}</td>");
                sb.AppendLine($"          <td>{H(a.DeviceType ?? "台式机")}</td>");
                sb.AppendLine($"          <td>{H(a.Brand ?? "")} {H(a.Model ?? "")}</td>");
                sb.AppendLine($"          <td style=\"font-size:11.5px;line-height:1.4;\">{H(spec)}</td>");
                sb.AppendLine($"          <td style=\"font-family:monospace;font-size:11px;\">{H(a.HostSN ?? "—")}</td>");
                sb.AppendLine($"          <td>{H(a.Status ?? "完好在用")}</td>");
                sb.AppendLine("        </tr>");
            }

            sb.AppendLine("      </tbody>");
            sb.AppendLine("    </table>");

            // 退库场景专属：高价值历史加装配件逆向拆卸核收警示
            if (docType == "退库")
            {
                if (upgradedParts != null && upgradedParts.Count > 0)
                {
                    sb.AppendLine("    <div style=\"margin-bottom:20px; border:2px dashed #dc2626; background:#fef2f2; border-radius:6px; padding:12px 16px;\">");
                    sb.AppendLine("      <div style=\"font-size:14px; font-weight:800; color:#b91c1c; margin-bottom:8px;\">");
                    sb.AppendLine("        ⚠️ 【高价值历史加装配件逆向核收与拆卸警示清单】");
                    sb.AppendLine("      </div>");
                    sb.AppendLine("      <div style=\"font-size:12px; color:#991b1b; margin-bottom:10px; line-height:1.5;\">");
                    sb.AppendLine("        系统检测到该设备在服役期间曾向 IT 耗材中心申请领用并加装过以下额外高价值配件。办理退库/报废时，IT 验收人员须现场拆卸核对并重新录入配件库，严禁随整机私带或流失！");
                    sb.AppendLine("      </div>");
                    sb.AppendLine("      <table class=\"asset-table\" style=\"background:#ffffff; margin-bottom:0;\">");
                    sb.AppendLine("        <thead>");
                    sb.AppendLine("          <tr style=\"background:#fee2e2; color:#991b1b;\">");
                    sb.AppendLine("            <th style=\"width:35px;\">#</th>");
                    sb.AppendLine("            <th>加装配件名称与型号</th>");
                    sb.AppendLine("            <th style=\"width:60px;\">数量</th>");
                    sb.AppendLine("            <th style=\"width:90px;\">加装日期</th>");
                    sb.AppendLine("            <th style=\"width:100px;\">原申请领用人</th>");
                    sb.AppendLine("            <th style=\"width:140px;\">现场拆机核收状态</th>");
                    sb.AppendLine("          </tr>");
                    sb.AppendLine("        </thead>");
                    sb.AppendLine("        <tbody>");
                    for (int k = 0; k < upgradedParts.Count; k++)
                    {
                        var part = upgradedParts[k];
                        sb.AppendLine("          <tr>");
                        sb.AppendLine($"            <td style=\"text-align:center;\">{k + 1}</td>");
                        sb.AppendLine($"            <td><strong>{H(part.ConsumableName)}</strong> ({H(part.ConsumableModel)})</td>");
                        sb.AppendLine($"            <td style=\"text-align:center;font-weight:bold;\">{part.Quantity} 件</td>");
                        sb.AppendLine($"            <td>{part.LogTime:yyyy-MM-dd}</td>");
                        sb.AppendLine($"            <td>{H(part.RecipientName)} ({H(part.Department)})</td>");
                        sb.AppendLine("            <td style=\"color:#b91c1c;font-weight:bold;\">⬜ 已现场拆卸回收</td>");
                        sb.AppendLine("          </tr>");
                    }
                    sb.AppendLine("        </tbody>");
                    sb.AppendLine("      </table>");
                    sb.AppendLine("    </div>");
                }
                else
                {
                    sb.AppendLine("    <div style=\"margin-bottom:16px; border:1px solid #bbf7d0; background:#f0fdf4; border-radius:6px; padding:10px 14px; font-size:12px; color:#166534;\">");
                    sb.AppendLine("      ✅ <strong>出厂黄金基线核验通过</strong>：该设备在台账服役记录中未曾额外加装过耗材配件，按原厂配置清单标准验收移交即可。");
                    sb.AppendLine("    </div>");
                }
            }

            // 退库场景专属：离职前夕外接移动存储(U盘)审计与泄密风险警示
            if (docType == "退库" && usbRisk != null)
            {
                if (usbRisk.HasRecentUncontrolledUsb)
                {
                    sb.AppendLine("    <div style=\"margin-bottom:20px; border:2px dashed #b45309; background:#fffbeb; border-radius:6px; padding:12px 16px;\">");
                    sb.AppendLine("      <div style=\"font-size:14px; font-weight:800; color:#b45309; margin-bottom:8px;\">");
                    sb.AppendLine($"        【离职前夕外接移动存储(U盘)审计与泄密风险警示】（近 {usbRisk.RecentDays} 天内曾有 {usbRisk.UncontrolledUsbCount} 个未受控设备接入）");
                    sb.AppendLine("      </div>");
                    sb.AppendLine("      <div style=\"font-size:12px; color:#92400e; margin-bottom:10px; line-height:1.5;\">");
                    sb.AppendLine("        系统底层取证检测到：该退库设备在离职前夕曾接入过以下【未经 IT 资产白名单认证的私人外来移动存储】。按集团信息安全审计守则，移交人必须声明未私自拷贝公司商业机密、源代码与客户资产，使用部门主管必须审核确认签字！");
                    sb.AppendLine("      </div>");
                    sb.AppendLine("      <table class=\"asset-table\" style=\"background:#ffffff; margin-bottom:0;\">");
                    sb.AppendLine("        <thead>");
                    sb.AppendLine("          <tr style=\"background:#fef3c7; color:#92400e;\">");
                    sb.AppendLine("            <th style=\"width:35px;\">#</th>");
                    sb.AppendLine("            <th style=\"width:95px;\">关联资产</th>");
                    sb.AppendLine("            <th>移动介质型号与名称</th>");
                    sb.AppendLine("            <th>硬件唯一序列号 (S/N)</th>");
                    sb.AppendLine("            <th style=\"width:55px;\">盘符</th>");
                    sb.AppendLine("            <th style=\"width:125px;\">最近插拔接入时间</th>");
                    sb.AppendLine("            <th style=\"width:105px;\">安全合规判定</th>");
                    sb.AppendLine("          </tr>");
                    sb.AppendLine("        </thead>");
                    sb.AppendLine("        <tbody>");
                    for (int u = 0; u < usbRisk.RiskyDevices.Count; u++)
                    {
                        var dev = usbRisk.RiskyDevices[u];
                        sb.AppendLine("          <tr>");
                        sb.AppendLine($"            <td style=\"text-align:center;\">{u + 1}</td>");
                        sb.AppendLine($"            <td style=\"font-family:monospace;\">{H(dev.SwNo)}</td>");
                        sb.AppendLine($"            <td><strong>{H(dev.DeviceName)}</strong></td>");
                        sb.AppendLine($"            <td style=\"font-family:monospace;font-size:11px;\">{H(dev.DeviceSerial)}</td>");
                        sb.AppendLine($"            <td style=\"text-align:center;\">{H(dev.DriveLetter)}</td>");
                        sb.AppendLine($"            <td>{H(dev.LastConnectedDisplay)}</td>");
                        sb.AppendLine("            <td style=\"color:#b45309;font-weight:bold;\">未受控私人 U 盘</td>");
                        sb.AppendLine("          </tr>");
                    }
                    sb.AppendLine("        </tbody>");
                    sb.AppendLine("      </table>");
                    sb.AppendLine("    </div>");
                }
                else
                {
                    sb.AppendLine("    <div style=\"margin-bottom:16px; border:1px solid #bbf7d0; background:#f0fdf4; border-radius:6px; padding:10px 14px; font-size:12px; color:#166534;\">");
                    sb.AppendLine($"      [合规通过] <strong>移动存储合规审计正常</strong>：近 {usbRisk.RecentDays} 天内未检测到非受信私人 U 盘接入痕迹。");
                    sb.AppendLine("    </div>");
                }
            }

            // 资产保管责任与使用守则（针对公司IT资产管理红线）
            sb.AppendLine("    <h3>资产合规保管责任承诺</h3>");
            sb.AppendLine("    <div class=\"terms-box\">");
            sb.AppendLine("      <ol>");
            sb.AppendLine("        <li><strong>妥善保管与专人专用</strong>：领用人对上述领用 IT 资产负有专人妥善保管与合规使用责任，非经 IT 部门审批不得私自转借他人。</li>");
            sb.AppendLine("        <li><strong>严禁私拆更换硬件</strong>：严禁私自拆开主机箱体、拔除或调换内部硬件配件（包括但不限于内存条、固态硬盘、机械硬盘、独立显卡等）。</li>");
            sb.AppendLine("        <li><strong>信息安全与合规守则</strong>：严格遵守公司信息安全制度，不使用公司设备接入非受信任外网，不存储、传播违规数据或未经授权软件。</li>");
            sb.AppendLine("        <li><strong>故障报修与遗失赔偿</strong>：设备遇故障请第一时间联系 IT 部门维修；若因违规操作、人为恶意损坏或保管不当遗失，按公司固定资产制度承担相应赔偿。</li>");
            sb.AppendLine("        <li><strong>离职调岗完好交还</strong>：员工工作岗位调动或离职时，须如数如实将上述资产及配套配件移交 IT 部门验收归档，完成清退方可办理离职审批手续。</li>");
            sb.AppendLine("      </ol>");
            sb.AppendLine("    </div>");

            // 双方签署盖章区
            sb.AppendLine("    <div class=\"sign-area\">");
            sb.AppendLine("      <div class=\"sign-box\">");
            sb.AppendLine($"        <div><strong>{(docType == "退库" ? "退库/移交人" : "领用/使用人")}确认签字：</strong></div>");
            sb.AppendLine("        <div class=\"sign-line\"></div>");
            sb.AppendLine("        <div style=\"font-size:12px;color:#64748b;\">签署日期：202___年____月____日</div>");
            sb.AppendLine("      </div>");

            sb.AppendLine("      <div class=\"sign-box\">");
            sb.AppendLine("        <div><strong>IT 资产管理员验收签字：</strong></div>");
            sb.AppendLine("        <div class=\"sign-line\"></div>");
            sb.AppendLine("        <div style=\"font-size:12px;color:#64748b;\">签署日期：202___年____月____日</div>");
            sb.AppendLine("      </div>");

            sb.AppendLine("      <div class=\"sign-box\">");
            sb.AppendLine("        <div><strong>使用部门主管审批：</strong></div>");
            sb.AppendLine("        <div class=\"sign-line\"></div>");
            sb.AppendLine("        <div style=\"font-size:12px;color:#64748b;\">审批日期：202___年____月____日</div>");
            sb.AppendLine("      </div>");
            sb.AppendLine("    </div>");

            sb.AppendLine("    <div class=\"footer-note\">");
            sb.AppendLine("      本单据一式两份，IT 资产管理中心归档一份，领用部门/领用人留存一份。系统电子单号核查无误后即生效。");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            string reportsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager", "handovers");
            Directory.CreateDirectory(reportsDir);
            string filePath = Path.Combine(reportsDir, $"handover-{docNo}.html");
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
            return filePath;
        }
    }
}
