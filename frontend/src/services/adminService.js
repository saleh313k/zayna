// ============================================
// src/services/adminService.js
// Admin-only API calls (all endpoints require the Admin role on the server).
// ============================================
import api from './api';

// Drop empty filters so they are not sent as empty query strings.
const clean = (params = {}) =>
  Object.fromEntries(Object.entries(params).filter(([, v]) => v !== '' && v !== null && v !== undefined));

export const adminService = {
  getStats: async () => (await api.get('/admin/stats')).data,

  getSalons: async (params) => (await api.get('/admin/salons', { params: clean(params) })).data,
  setSalonVerification: async (id, isVerified) =>
    (await api.put(`/admin/salons/${id}/verification`, { isVerified })).data,

  getUsers: async (params) => (await api.get('/admin/users', { params: clean(params) })).data,
  setUserActive: async (id, isActive) => (await api.put(`/admin/users/${id}/status`, { isActive })).data,

  getBookings: async (params) => (await api.get('/admin/bookings', { params: clean(params) })).data,

  // Reports (real data). downloadBookingsCsv saves a CSV file with no customer personal data.
  getReportSummary: async (params) => (await api.get('/admin/reports/summary', { params: clean(params) })).data,
  downloadBookingsCsv: async (params) => {
    const response = await api.get('/admin/reports/bookings.csv', { params: clean(params), responseType: 'blob' });
    const url = window.URL.createObjectURL(response.data);
    const link = document.createElement('a');
    link.href = url;
    link.download = `zayna-bookings-${params.from}-${params.to}.csv`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
  },

  // Review moderation
  getReviews: async (params) => (await api.get('/admin/reviews', { params: clean(params) })).data,
  removeReviewComment: async (id) => (await api.post(`/admin/reviews/${id}/remove-comment`)).data,
  deleteReview: async (id) => (await api.delete(`/admin/reviews/${id}`)).data,
};
