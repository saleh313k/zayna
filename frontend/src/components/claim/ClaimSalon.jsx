// ============================================
// src/components/claim/ClaimSalon.jsx
// There is no claim endpoint yet, so this page never says a request was "sent".
// It prepares a WhatsApp message that the owner sends themselves.
// ============================================
import React, { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from '../common/Layout';
import { salonService } from '../../services/salonService';

const WHATSAPP_NUMBER = import.meta.env.VITE_WHATSAPP_NUMBER || '96891241276';
const FIELDS = [
  ['name', 'claim.ownerName', { autoComplete: 'name', required: true }],
  ['phone', 'claim.phone', { type: 'tel', autoComplete: 'tel', required: true, minLength: 6, maxLength: 20 }],
  ['business', 'claim.business', { autoComplete: 'organization', required: true }],
  ['city', 'claim.city', { autoComplete: 'address-level2' }],
];

const ClaimSalon = () => {
  const { salonId } = useParams();
  const { t } = useTranslation();
  const [form, setForm] = useState({ name: '', phone: '', business: '', city: '' });
  const [link, setLink] = useState('');

  useEffect(() => {
    let alive = true;
    salonService.getPublicSalonById(salonId)
      .then((s) => alive && s?.name && setForm((f) => ({ ...f, business: f.business || s.name })))
      .catch(() => {}); // the owner can still type the business name
    return () => { alive = false; };
  }, [salonId]);

  const change = (e) => { setForm({ ...form, [e.target.name]: e.target.value }); setLink(''); };

  const submit = (e) => {
    e.preventDefault();
    const text = [
      t('claim.messageIntro'),
      ...FIELDS.map(([name, key]) => `${t(key)}: ${form[name]}`),
      `ID: ${salonId}`,
    ].join('\n');
    const url = `https://wa.me/${WHATSAPP_NUMBER}?text=${encodeURIComponent(text)}`;
    setLink(url);
    window.open(url, '_blank', 'noopener');
  };

  return (
    <Layout>
      <div className="max-w-xl mx-auto">
        <h1 className="text-3xl text-primary mb-2">{t('claim.title')}</h1>
        <p className="text-gray-600 mb-6">{t('claim.subtitle')}</p>

        <form onSubmit={submit} className="card space-y-4">
          {FIELDS.map(([name, key, props]) => (
            <div key={name}>
              <label htmlFor={`claim-${name}`} className="block text-sm font-medium mb-1">{t(key)}</label>
              <input id={`claim-${name}`} name={name} value={form[name]} onChange={change} maxLength={100} className="input-field" {...props} />
            </div>
          ))}
          <button type="submit" className="btn-primary w-full">{t('claim.submit')}</button>
          {link && (
            <p role="status" className="text-sm text-gray-700">
              {t('claim.pressSend')}{' '}
              <a href={link} target="_blank" rel="noreferrer" className="text-primary underline">{t('claim.openAgain')}</a>
            </p>
          )}
        </form>

        <p className="text-center text-sm text-gray-600 mt-6">
          {t('claim.newSalon')}{' '}
          <Link to="/register" className="text-primary font-medium underline">{t('claim.register')}</Link>
        </p>
      </div>
    </Layout>
  );
};

export default ClaimSalon;