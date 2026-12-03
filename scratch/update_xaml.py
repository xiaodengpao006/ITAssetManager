import os
import re

xaml_path = r'ITAssetManager.Wpf/QrCodeWindow.xaml'
cs_path = r'ITAssetManager.Wpf/QrCodeWindow.xaml.cs'

# 1. Update QrCodeWindow.xaml
with open(xaml_path, 'r', encoding='utf-8') as f:
    xaml_content = f.read()

old_cb_items = '''                                <ComboBox x:Name="cbTemplate" Grid.Column="1" Style="{StaticResource FieldCombo}" SelectionChanged="CbTemplate_Changed">
                                    <ComboBoxItem Content="✨ 2026 旗舰极光版（推荐：科技蓝调 · 极简微圆角 · 现代化多维排版）" />
                                    <ComboBoxItem Content="💎 2026 极简钛金版（瑞士极简 · 黄金比例 · 呼吸感设计）" />
                                    <ComboBoxItem Content="🛡️ 2026 工业安全版（深色标头 · 防伪防撕 · 坚固机房标签）" />
                                    <ComboBoxItem Content="🖨️ 2026 热敏高保真版（斑马/得力等热敏机 · 纯黑白零毛刺）" />
                                    <ComboBoxItem Content="⭐ 工业高对比上下分区版（传统经典：大编号+条码+大二维码）" />
                                    <ComboBoxItem Content="📑 经典商务双线版（传统财务与国企资产审计表格）" />
                                    <ComboBoxItem Content="📏 机房狭窄条形版（服务器刀片/交换机/外设紧凑贴标）" />
                                </ComboBox>'''

new_cb_items = '''                                <ComboBox x:Name="cbTemplate" Grid.Column="1" Style="{StaticResource FieldCombo}" SelectionChanged="CbTemplate_Changed">
                                    <ComboBoxItem Content="✨ 硅谷极简科技版（推荐：Apple / Stripe 风格 · 极致克制 · 现代留白美学）" />
                                    <ComboBoxItem Content="🏢 大厂数字化流转版（字节跳动 / 腾讯 飞书企微风格 · 左右黄金双分栏 · 扫码极速响应）" />
                                    <ComboBoxItem Content="🛡️ 高端哑银工业耐候版（华为 / 3M / Brady 风格 · 哑银金属质感 · 机房服务器/交换机）" />
                                    <ComboBoxItem Content="🖨️ 斑马工业热敏纯黑白版（Zebra / TSC 官方标准 · 零灰度无网点 · 条码机高保真）" />
                                    <ComboBoxItem Content="💎 瑞士国际主义排版（Helvetica / 纯黑白几何 · 极简几何网格）" />
                                    <ComboBoxItem Content="📑 经典财务审计双线版（传统国企与集团审计标准 · 表格式稳重双线）" />
                                    <ComboBoxItem Content="📏 狭窄设备刀片条形版（服务器导轨/外设紧凑贴标）" />
                                </ComboBox>'''

# Normalize line endings for replacement
xaml_content = xaml_content.replace('\r\n', '\n')
old_cb_norm = old_cb_items.replace('\r\n', '\n')
new_cb_norm = new_cb_items.replace('\r\n', '\n')

if old_cb_norm in xaml_content:
    xaml_content = xaml_content.replace(old_cb_norm, new_cb_norm)
    with open(xaml_path, 'w', encoding='utf-8', newline='\r\n') as f:
        f.write(xaml_content.replace('\n', '\r\n'))
    print("QrCodeWindow.xaml updated successfully!")
else:
    print("ERROR: old_cb_norm not found in QrCodeWindow.xaml!")
