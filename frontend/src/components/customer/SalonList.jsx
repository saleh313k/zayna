
// ============================================
// src/components/customer/SalonList.jsx
// ============================================
import React, { useState, useEffect } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { salonService } from '../../services/salonService';
import { bookingService } from '../../services/bookingService';
import { formatMoney, localized } from '../../utils/bookingFormat';
import Layout from '../common/Layout';
import { FiMapPin, FiPhone, FiStar } from 'react-icons/fi';
import { useAuth } from '../../contexts/AuthContext';
import { bookingPath, listingCity, listingName } from '../../utils/directory';
import { toSlug } from '../../utils/slug';


const SalonList = () => {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();

  const [salons, setSalons] = useState([]);
  const [loading, setLoading] = useState(true);
  const [searchTerm, setSearchTerm] = useState('');
  const [loadError, setLoadError] = useState(false);
  const [params, setParams] = useSearchParams();
  const city = params.get('city') || '';
  const [revealedPhones, setRevealedPhones] = useState({});
  // Registered, approved salons that can be booked online with Zayna (separate from the directory below).
  const [bookable, setBookable] = useState([]);

  useEffect(() => {
    let alive = true;
    bookingService.getBookableSalons()
      .then((d) => alive && setBookable(d.salons || []))
      .catch(() => alive && setBookable([])); // the directory below still works if this fails
    return () => { alive = false; };
  }, []);
  const navigate = useNavigate();

  useEffect(() => {
    fetchSalons();
  }, []);

  const handleRevealPhone = (salonId) => {
    setRevealedPhones((prev) => ({
      ...prev,
      [salonId]: true,
    }));

    // اینجا بعدا میتونی API آمار بزنی
    // analyticsService.trackPhoneClick(salonId)
  };
  const fetchSalons = async () => {
    setLoading(true);
    setLoadError(false);
    try {
      const data = await salonService.getAllPublicSalons();
      setSalons(data || []);
    } catch {
      setLoadError(true);
    } finally {
      setLoading(false);
    }
  };

  // The directory has no separate city field yet, so a city also matches the address.
  const matches = (salon) => {
    const text = `${salon.name || ''} ${salon.nameAr || ''} ${salon.city || ''} ${salon.cityAr || ''} ${salon.address || ''}`.toLowerCase();
    return text.includes(searchTerm.trim().toLowerCase()) && text.includes(city.toLowerCase());
  };
  const filteredSalons = salons.filter(matches);
  const filteredBookable = bookable.filter(matches);

  if (loading) {
    return (
      <Layout>
        <div className="flex justify-center items-center h-64">
          <div className="spinner"></div>
        </div>
      </Layout>
    );
  }

  return (
    <Layout>
      <div className="max-w-7xl mx-auto">
        {/* Header */}
        <div className="mb-8">
          <h1 className="text-3xl font-bold text-primary mb-4">{t('nav.salons')}</h1>

          <input
            type="search"
            aria-label={t('common.search')}
            placeholder={t('common.search')}
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
            className="input-field max-w-md"
          />
          {city && (
            <p className="mt-3 text-sm text-gray-700">
              {t('salon.cityFilter', { city })}{' '}
              <button type="button" className="text-primary underline" onClick={() => setParams({})}>{t('salon.showAll')}</button>
            </p>
          )}
        </div>

        {/* Book online with Zayna */}
        {filteredBookable.length > 0 && (
          <div className="mb-10">
            <h2 className="text-2xl font-semibold mb-4">{t('bookingFlow.bookOnlineTitle', 'Book online with Zayna')}</h2>
            <div className="grid md:grid-cols-2 lg:grid-cols-3 gap-6">

              {filteredBookable
                .map((s) => (
                  <div key={s.id} className="card hover:shadow-xl transition-all flex flex-col">
                                                  <div className="relative aspect-video bg-gradient-to-br from-primary/20 to-accent/20 rounded-lg mb-4 flex items-center justify-center overflow-hidden">
                  {/* Image */}
                  {s.photoUrl ? (
                    <img
                      src={s.photoUrl}
                      alt={s.name}
                      className="w-full h-full object-cover"
                    />
                  ) : (
                    <div className="text-6xl">💈</div>
                  )}
                </div>
                    <span className="self-start px-3 py-1 text-xs font-semibold rounded-full bg-green-600 text-white mb-3">
                      {t('salon.verified', 'Verified')}
                    </span>
                    <h3 className="text-lg font-semibold mb-1">{localized(i18n.language, s.name, s.nameAr)}</h3>
                    <p className="text-sm text-gray-600 flex items-center mb-4">
                      <FiMapPin className="me-2 shrink-0" />
                      {[s.city, s.address].filter(Boolean).join(' - ') || '-'}
                    </p>
                    <div className="mt-auto flex justify-between items-center">
                      <span className="text-sm text-gray-600">
                        {t('bookingFlow.fromPrice', 'From {{price}}', { price: formatMoney(s.fromPrice) })}
                      </span>
                      <Link to={`/book?salonId=${s.id}`} className="btn-primary">
                        {t('bookingFlow.bookNow', 'Book now')}
                      </Link>
                    </div>
                  </div>
                ))}
            </div>
          </div>
        )}

        {/* Grid */}
        <div className="grid md:grid-cols-2 lg:grid-cols-3 gap-6 items-stretch">
          {filteredSalons.map((salon) => {
            const isActive = salon.isActive === true;

            return (
              <div key={salon.id} className="card hover:shadow-xl transition-all group flex flex-col h-full">
                <div className="relative aspect-video bg-gradient-to-br from-primary/20 to-accent/20 rounded-lg mb-4 flex items-center justify-center overflow-hidden">
                  {/* Image */}
                  {salon.photoUrl ? (
                    <img
                      src={salon.photoUrl}
                      alt={listingName(salon, i18n.language)}
                      className="w-full h-full object-cover"
                    />
                  ) : (
                    <div className="text-6xl">💈</div>
                  )}
                </div>

                <div className="relative group inline-block mb-2">

                  {/* VERIFIED */}
                  {salon.isActive && (
                    <span className="px-3 py-1 text-xs font-semibold rounded-full bg-green-600 text-white shadow">
                      {t('salon.verified', 'Verified')}
                    </span>
                  )}

                  {/* CALL TO BOOK */}
                  {!salon.isActive && salon.phone && (
                    <>
                      <span className="px-2 py-1 text-xs font-medium rounded-full bg-yellow-100 text-yellow-800 cursor-pointer">
                        {t('salon.unclaimed')}
                      </span>

                      {/* Tooltip */}
                      <div
                        className="
          absolute bottom-full left-1/2 -translate-x-1/2 mb-2
          hidden group-hover:block
          bg-black text-white text-xs rounded-lg px-3 py-2
          whitespace-nowrap z-50
        "
                      >
                        {t(
                          'salon.callToBookTooltip',
                          'Online booking not available. Please call to book'
                        )}
                      </div>
                    </>
                  )}

                </div>

                {/* Name */}
                <Link to={`/salons/${toSlug(salon.city || 'muscat')}/${toSlug(salon.name)}-${salon.id}`}>
                  <h3 className="text-xl font-semibold text-primary group-hover:text-accent transition-colors mb-2">
                    {listingName(salon, i18n.language)}
                  </h3>
                </Link>

                {/* Info */}
                <div className="space-y-2 text-sm text-gray-600">
                  {salon.address && (
                    <div className="flex items-center">
                      <FiMapPin className="me-2 flex-shrink-0" />
                      <span className="truncate">{[listingCity(salon, i18n.language), salon.address].filter(Boolean).join(' · ')}</span>
                    </div>
                  )}

                  {salon.phone && (
                    <button
                      type="button"
                      className="flex items-center text-start"
                      onClick={() => {
                        if (!user) {
                          navigate('/login?redirect=salons');
                          return;
                        }
                        handleRevealPhone(salon.id);
                      }}
                    >
                      <FiPhone className="me-2 flex-shrink-0" />
                      {!user ? (
                        <span className="text-gray-500 hover:text-primary transition">
                          ***** {t('auth.loginToView')}
                        </span>
                      ) : revealedPhones[salon.id] ? (
                        <span className="font-medium">{salon.phone}</span>
                      ) : (
                        <span className="tracking-widest text-gray-500 hover:text-primary transition">
                          ***** {t('salon.clickToShowNumber')}
                        </span>
                      )}
                    </button>
                  )}
                </div>

                {/* Footer */}
                <div className="mt-auto pt-4 border-t flex justify-between items-center">
                  {/* Rating */}
                  {salon?.rating != null ? (
                    <div className="flex items-center text-accent">
                      <FiStar className="me-1 fill-current text-sm" />

                      <span className="font-semibold">{Number(salon.rating).toFixed(1)}</span>

                      {salon.reviews != null && (
                        <span className="text-gray-500 text-sm ms-1">({salon.reviews})</span>
                      )}
                    </div>
                  ) : (
                    <div />
                  )}

                  {/* CTA */}
                  <div className="flex flex-col items-end">
                    <span className="text-gray-500 text-sm">{salon.isClaimed === false && t('salon.areYouTheOwner')}</span>

                    {isActive ? (
                      <Link to={bookingPath(salon)} className="text-green-700 text-sm font-medium underline">
                        {t('salon.bookNow')}
                      </Link>
                    ) : salon.isClaimed === false && (
                      <Link
                        to={`/claim/${salon.id}`}
                        className="text-primary font-medium hover:underline"
                      >
                        {t('salon.claim')}
                      </Link>
                    )}
                  </div>
                </div>
              </div>
            );
          })}
        </div>

        {/* Empty */}
        {loadError && (
          <div className="card text-center py-12" role="alert">
            <p className="text-red-600 mb-4">{t('salon.loadError')}</p>
            <button type="button" className="btn-outline" onClick={fetchSalons}>{t('admin.retry')}</button>
          </div>
        )}
        {!loadError && filteredSalons.length === 0 && filteredBookable.length === 0 && (
          <div className="card text-center py-12">
            <p className="text-gray-500">{t('common.noData')}</p>
          </div>
        )}
      </div>
    </Layout>
  );
};

export default SalonList;
