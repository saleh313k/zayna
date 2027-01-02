import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { bookingService } from '../../services/bookingService';
import { reviewService } from '../../services/reviewService';

// Services, team and ZAYNA reviews of a bookable salon. Unclaimed listings have none of these.
export default function SalonOfferings({ salonId }) {
  const { t, i18n } = useTranslation();
  const [options, setOptions] = useState(null);
  const [reviews, setReviews] = useState(null);
  const [failed, setFailed] = useState(false);
  const name = (x) => (i18n.language.startsWith('ar') && x.nameAr) || x.name || x.nameAr;

  useEffect(() => {
    let stale = false;
    setOptions(null); setReviews(null); setFailed(false);
    bookingService.getBookingOptions(salonId).then((d) => !stale && setOptions(d)).catch(() => !stale && setFailed(true));
    reviewService.getSalonReviews(salonId, 1, 5).then((d) => !stale && setReviews(d)).catch(() => {});
    return () => { stale = true; };
  }, [salonId]);

  if (failed) return <p role="alert" className="text-gray-600">{t('salon.servicesError')}</p>;
  if (!options) return <p role="status" className="text-gray-600">{t('salon.servicesLoading')}</p>;

  return (
    <>
      {options.services?.length > 0 && (
        <section>
          <h2 className="text-xl font-semibold text-primary mb-3">{t('salon.servicesPrices')}</h2>
          <ul className="card divide-y">
            {options.services.map((s) => (
              <li key={s.id} className="flex justify-between gap-4 py-2">
                <bdi>{name(s)}</bdi>
                <span className="whitespace-nowrap">{t('salon.serviceMeta', { minutes: s.durationMinutes, price: Number(s.price).toFixed(3) })}</span>
              </li>
            ))}
          </ul>
        </section>
      )}
      {options.stylists?.length > 0 && (
        <section>
          <h2 className="text-xl font-semibold text-primary mb-3">{t('salon.team')}</h2>
          <ul className="flex flex-wrap gap-2">
            {options.stylists.map((s) => <li key={s.id} className="card py-2"><bdi>{name(s)}</bdi></li>)}
          </ul>
        </section>
      )}
      {reviews?.reviews?.length > 0 && (
        <section>
          <h2 className="text-xl font-semibold text-primary mb-3">
            {t('salon.zaynaReviews', { rating: reviews.avgRating, count: reviews.totalReviews })}
          </h2>
          <ul className="space-y-2">
            {reviews.reviews.map((r) => (
              <li key={r.id} className="card">
                <strong><bdi>{r.customerName}</bdi></strong> · {r.rating}/5
                {r.comment && <p dir="auto">{r.comment}</p>}
              </li>
            ))}
          </ul>
        </section>
      )}
    </>
  );
}
