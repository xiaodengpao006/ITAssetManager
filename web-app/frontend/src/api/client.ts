import axios, { type AxiosError } from 'axios';

// 本地存储 JWT 令牌的键名
export const AUTH_TOKEN_STORAGE_KEY = 'assetos_jwt_token';

/**
 * 统一 HTTP 客户端：
 * 1. 自动在请求头附加 Authorization: Bearer <token>。
 * 2. 统一处理 401 未认证响应并清理过期令牌。
 */
export const httpClient = axios.create({
  baseURL: '/api',
  timeout: 30000,
});

httpClient.interceptors.request.use((requestConfig) => {
  const savedToken = localStorage.getItem(AUTH_TOKEN_STORAGE_KEY);
  if (savedToken) {
    requestConfig.headers.Authorization = `Bearer ${savedToken}`;
  }
  return requestConfig;
});

httpClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError<{ error?: string } | Blob>) => {
    if (error.response?.status === 401 && !window.location.pathname.startsWith('/login')) {
      localStorage.removeItem(AUTH_TOKEN_STORAGE_KEY);
      window.location.href = '/login';
    }

    let serverMessage = error.message || '网络请求失败';
    const responseData = error.response?.data;
    if (responseData instanceof Blob) {
      // 下载类接口（responseType: 'blob'）报错时，尝试解析后端返回的 JSON 错误消息
      try {
        const rawText = await responseData.text();
        const parsedJson = JSON.parse(rawText) as { error?: string };
        if (parsedJson.error) {
          serverMessage = parsedJson.error;
        }
      } catch {
        // 非 JSON 载荷保持默认错误文案
      }
    } else if (responseData && typeof responseData === 'object' && 'error' in responseData && responseData.error) {
      serverMessage = responseData.error;
    }
    return Promise.reject(new Error(serverMessage));
  },
);
