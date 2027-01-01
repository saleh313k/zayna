// ============================================
// src/services/api.js
// ============================================
import axios from 'axios';

const API_URL = import.meta.env.VITE_API_URL || 'https://localhost:7001/api';

const api = axios.create({
  baseURL: API_URL,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Request interceptor to add token
api.interceptors.request.use(
  (config) => {
    config.headers['Accept-Language'] = localStorage.getItem('language') === 'ar' ? 'ar' : 'en';
    const token = localStorage.getItem('token');
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => Promise.reject(error)
);

// Response interceptor for error handling
api.interceptors.response.use(
  (response) => response,
  (error) => {
    const sent = error.config?.headers?.Authorization;
    const current = localStorage.getItem('token');
    const sentToken = Boolean(sent) && sent === `Bearer ${current}`;
    const signingIn = /\/auth\/(login-email|register-email|google)$/.test(error.config?.url || '');
    if (error.response?.status === 401 && sentToken && !signingIn) {
      localStorage.removeItem('token');
      localStorage.removeItem('user');
      const from = window.location.pathname + window.location.search;
      window.location.href = `/login?redirect=${encodeURIComponent(from)}`;
    }
    return Promise.reject(error);
  }
);

export default api;
