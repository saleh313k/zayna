import api from './api';

export const whatsappService = {
  get: async () => (await api.get('/owner/whatsapp')).data,
  connect: async (body) => (await api.post(`/owner/whatsapp/connect`, body)).data,
  disconnect: async () => (await api.post(`/owner/whatsapp/disconnect`)).data,
  saveSettings: async (body) => (await api.put(`/owner/whatsapp/settings`, body)).data,
  conversations: async (params) => (await api.get(`/owner/whatsapp/conversations`, { params })).data,
  messages: async (id) => (await api.get(`/owner/whatsapp/conversations/${id}/messages`)).data,
  setHuman: async (id, human) => (human
    ? await api.post(`/owner/whatsapp/conversations/${id}/takeover`)
    : await api.post(`/owner/whatsapp/conversations/${id}/release`)).data,
  reply: async (id, text) => (await api.post(`/owner/whatsapp/conversations/${id}/reply`, { text })).data,
  erase: async (id) => (await api.delete(`/owner/whatsapp/conversations/${id}`)).data,
  stats: async () => (await api.get(`/owner/whatsapp/stats`)).data,
};
