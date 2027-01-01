// Contract: backend/SALON_CLAIMS_API.md
import api from './api';

export const claimService = {
  listingStatus: async (listingId) => (await api.get(`/publicsalons/${listingId}/claim-status`)).data,
  submit: async (listingId, claim) => (await api.post(`/publicsalons/${listingId}/claims`, claim)).data,
  getMine: async () => (await api.get('/claims/mine')).data.claims || [],
  cancel: async (claimId) => (await api.post(`/claims/${claimId}/cancel`)).data,

  adminList: async (params) => (await api.get('/admin/claims', { params })).data,
  adminGet: async (claimId) => (await api.get(`/admin/claims/${claimId}`)).data,
  verify: async (claimId, payload) => (await api.post(`/admin/claims/${claimId}/verify`, payload)).data,
  approve: async (claimId, reason) => (await api.post(`/admin/claims/${claimId}/approve`, { reason })).data,
  reject: async (claimId, reason) => (await api.post(`/admin/claims/${claimId}/reject`, { reason })).data,
};
