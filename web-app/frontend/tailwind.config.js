/** @type {import('tailwindcss').Config} */
export default {
  content: ['./index.html', './src/**/*.{vue,js,ts,jsx,tsx}'],
  darkMode: ['class', '[data-theme="dark"]'],
  theme: {
    extend: {
      fontFamily: {
        sans: ['"Inter"', '"Microsoft YaHei UI"', '"PingFang SC"', 'system-ui', 'sans-serif'],
        mono: ['"Cascadia Code"', '"Consolas"', '"Microsoft YaHei UI"', 'monospace'],
      },
      borderRadius: {
        card: '12px',
        console: '10px',
      },
    },
  },
  plugins: [],
};
