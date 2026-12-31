import api from './api';

const base = '/owner/whatsapp';
export const whatsappService = {
  get: async () => (await api.get(base)).data,
  connect: async (body) => (await api.post(`${base}/connect`, body)).data,
  disconnect: async () => (await api.post(`${base}/disconnect`)).data,
  saveSettings: async (body) => (await api.put(`${base}/settings`, body)).data,
  conversations: async (params) => (await api.get(`${base}/conversations`, { params })).data,
  messages: async (id) => (await api.get(`${base}/conversations/${id}/messages`)).data,
  setHuman: async (id, human) => (await api.post(`${base}/conversations/${id}/${human ? 'takeover' : 'release'}`)).data,
  reply: async (id, text) => (await api.post(`${base}/conversations/${id}/reply`, { text })).data,
  erase: async (id) => (await api.delete(`${base}/conversations/${id}`)).data,
  stats: async () => (await api.get(`${base}/stats`)).data,
};
