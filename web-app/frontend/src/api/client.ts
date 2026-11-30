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
  (error: AxiosError<{ error?: string }>) => {
    if (error.response?.status === 401 && !window.location.pathname.startsWith('/login')) {
      localStorage.removeItem(AUTH_TOKEN_STORAGE_KEY);
      window.location.href = '/login';
    }
    const serverMessage = error.response?.data?.error || error.message || '网络请求失败';
    return Promise.reject(new Error(serverMessage));
  },
);
