// ============================================
// src/components/admin/Reports.jsx
// Real reports from GET /api/admin/reports/summary and a CSV export of bookings (no customer personal data).
// Dates are the salons' local booking dates. "Revenue" = total price of COMPLETED bookings; customers pay at the salon,
// so this is expected revenue, not money processed by ZAYNA.
// ============================================
import React, { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'react-toastify';
import { FiDownload } from 'react-icons/fi';
import Layout from '../common/Layout';
import { adminService } from '../../services/adminService';
import { ErrorState, Spinner, formatDate, formatMoney } from './adminUi';

const pad = (n) => String(n).padStart(2, '0');
const toInputDate = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const daysAgo = (n) => {
  const d = new Date();
  d.setDate(d.getDate() - n);
  return d;
};

const Kpi = ({ label, value }) => (
  <div className="card">
    <p className="text-sm text-gray-600">{label}</p>
    <p className="text-3xl font-bold text-primary mt-1">{value}</p>
  </div>
);

const Reports = () => {
  const { t } = useTranslation();
  const [from, setFrom] = useState(toInputDate(daysAgo(29)));
  const [to, setTo] = useState(toInputDate(new Date()));
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(false);
  const [downloading, setDownloading] = useState(false);
  const requestId = useRef(0);

  const load = useCallback(async () => {
    const id = ++requestId.current;
    setLoading(true);
    setError(false);
    try {
      const result = await adminService.getReportSummary({ from, to });
      if (id === requestId.current) setData(result);
    } catch {
      if (id === requestId.current) setError(true);
    } finally {
      if (id === requestId.current) setLoading(false);
    }
  }, [from, to]);

  useEffect(() => { load(); }, [load]);

  const count = (status) => data?.byStatus?.find((s) => s.status === status)?.count ?? 0;

  const download = async () => {
    setDownloading(true);
    try {
      await adminService.downloadBookingsCsv({ from, to });
    } catch {
      toast.error(t('common.error'));
    } finally {
      setDownloading(false);
    }
  };

  return (
    <Layout>
      <div className="max-w-7xl mx-auto">
        <div className="mb-8">
          <h1 className="text-3xl font-bold text-primary mb-2">{t('admin.reportsTitle', 'Reports & analytics')}</h1>
          <p className="text-gray-600">
            {t('admin.reportsSubtitle', 'Real figures from your bookings. Revenue is the total of completed bookings (customers pay at the salon).')}
          </p>
        </div>

        <div className="card mb-6">
          <div className="flex flex-wrap items-end gap-4">
            <label className="text-sm">
              <span className="block mb-1 text-gray-600">{t('admin.rpFrom', 'From')}</span>
              <input type="date" className="input-field" value={from} max={to} onChange={(e) => setFrom(e.target.value)} />
            </label>
            <label className="text-sm">
              <span className="block mb-1 text-gray-600">{t('admin.rpTo', 'To')}</span>
              <input type="date" className="input-field" value={to} min={from} onChange={(e) => setTo(e.target.value)} />
            </label>
            <button type="button" onClick={download} disabled={downloading} className="btn-outline inline-flex items-center gap-2">
              <FiDownload aria-hidden="true" />
              {downloading ? t('common.loading', 'Loading...') : t('admin.rpDownloadCsv', 'Download bookings (CSV)')}
            </button>
          </div>
          <p className="text-xs text-gray-500 mt-3">
            {t('admin.rpCsvNote', 'The CSV contains no customer names, phone numbers or emails. Ranges are limited to one year.')}
          </p>
        </div>

        {loading && !data ? (
          <Spinner />
        ) : error ? (
          <ErrorState onRetry={load} />
        ) : data && (
          <div className={loading ? 'opacity-60' : ''}>
            <div className="grid sm:grid-cols-2 lg:grid-cols-4 gap-6 mb-6">
              <Kpi label={t('admin.rpTotal', 'Bookings')} value={data.totalBookings} />
              <Kpi label={t('admin.rpCompleted', 'Completed')} value={count('Completed')} />
              <Kpi label={t('admin.rpCancelled', 'Cancelled')} value={count('Cancelled')} />
              <Kpi label={t('admin.rpNoShow', 'No-shows')} value={count('NoShow')} />
              <Kpi label={t('admin.rpRevenue', 'Revenue (completed)')} value={formatMoney(data.completedRevenue)} />
              <Kpi label={t('admin.rpNewCustomers', 'New customers')} value={data.newCustomers} />
              <Kpi label={t('admin.rpNewSalons', 'New salons')} value={data.newSalons} />
            </div>

            <div className="grid lg:grid-cols-2 gap-6 mb-6">
              <div className="card">
                <h2 className="text-xl font-semibold mb-3">{t('admin.rpTopSalons', 'Top salons (completed bookings)')}</h2>
                {data.topSalons.length === 0 ? (
                  <p className="text-gray-500">{t('admin.rpNoData', 'No data for this period.')}</p>
                ) : (
                  <table className="w-full text-sm">
                    <tbody>
                      {data.topSalons.map((s) => (
                        <tr key={s.salonId} className="border-b last:border-0">
                          <td className="py-2">{s.name || '-'}</td>
                          <td className="py-2 text-end">{s.bookings}</td>
                          <td className="py-2 text-end font-medium">{formatMoney(s.revenue)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </div>

              <div className="card">
                <h2 className="text-xl font-semibold mb-3">{t('admin.rpTopServices', 'Top services (completed bookings)')}</h2>
                {data.topServices.length === 0 ? (
                  <p className="text-gray-500">{t('admin.rpNoData', 'No data for this period.')}</p>
                ) : (
                  <table className="w-full text-sm">
                    <tbody>
                      {data.topServices.map((s) => (
                        <tr key={s.serviceId} className="border-b last:border-0">
                          <td className="py-2">{s.name || '-'}</td>
                          <td className="py-2 text-end">{s.bookings}</td>
                          <td className="py-2 text-end font-medium">{formatMoney(s.revenue)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </div>
            </div>

            <div className="card">
              <h2 className="text-xl font-semibold mb-3">{t('admin.rpDaily', 'Bookings per day')}</h2>
              {data.daily.length === 0 ? (
                <p className="text-gray-500">{t('admin.rpNoData', 'No data for this period.')}</p>
              ) : (
                <div className="overflow-x-auto max-h-96">
                  <table className="w-full text-sm">
                    <thead>
                      <tr className="border-b">
                        <th className="text-start py-2">{t('admin.date', 'Date')}</th>
                        <th className="text-end py-2">{t('admin.rpTotal', 'Bookings')}</th>
                        <th className="text-end py-2">{t('admin.rpCompleted', 'Completed')}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.daily.map((d) => (
                        <tr key={d.date} className="border-b last:border-0">
                          <td className="py-2">{formatDate(d.date)}</td>
                          <td className="py-2 text-end">{d.bookings}</td>
                          <td className="py-2 text-end">{d.completed}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </div>
        )}
      </div>
    </Layout>
  );
};

export default Reports;
