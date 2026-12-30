// ============================================
// src/services/notificationService.js
// The signed-in user's own in-app notifications (real data; the server filters by the caller).
// ============================================
import api from './api';

export const notificationService = {
  list: async ({ page = 1, pageSize = 10, unreadOnly = false } = {}) =>
    (await api.get('/notifications', { params: { page, pageSize, unreadOnly } })).data,

  unreadCount: async () => (await api.get('/notifications/unread-count')).data.count,

  markRead: async (id) => (await api.post(`/notifications/${id}/read`)).data,

  markAllRead: async () => (await api.post('/notifications/read-all')).data
};
