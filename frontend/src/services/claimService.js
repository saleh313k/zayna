// Contract: frontend/BACKEND_REQUESTS.md, "Salon claims".
import api from './api';

export const claimService = {
  getMine: async () => {
    const response = await api.get('/salon-claims/mine');
    return response.data.claims || [];
  },
  create: async (claim) => {
    const response = await api.post('/salon-claims', claim);
    return response.data.claim;
  },
  adminList: async (params) => {
    const response = await api.get('/admin/salon-claims', { params });
    return response.data;
  },
  approve: async (id) => {
    const response = await api.post(`/admin/salon-claims/${id}/approve`);
    return response.data;
  },
  reject: async (id, reason) => {
    const response = await api.post(`/admin/salon-claims/${id}/reject`, { reason });
    return response.data;
  },
};
