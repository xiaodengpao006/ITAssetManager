/**
 * ECharts 按需引入模块（Tree-Shaking 优化）。
 * 仅注册当前系统实际用到的饼图、柱状图、折线图及基础组件，
 * 避免全量引入 echarts 导致前端产物膨胀超过 1 MB。
 */
import * as echarts from 'echarts/core';
import { BarChart, LineChart, PieChart } from 'echarts/charts';
import { GridComponent, LegendComponent, TooltipComponent } from 'echarts/components';
import { CanvasRenderer } from 'echarts/renderers';
import type { ECharts } from 'echarts/core';

echarts.use([
  BarChart,
  LineChart,
  PieChart,
  GridComponent,
  LegendComponent,
  TooltipComponent,
  CanvasRenderer,
]);

export { echarts };
export type { ECharts };
