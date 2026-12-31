import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FiArrowRight, FiChevronLeft, FiChevronRight, FiMapPin, FiPhone, FiScissors, FiSearch, FiStar } from 'react-icons/fi';
import { useAuth } from '../../contexts/AuthContext';
import { useLanguage } from '../../contexts/LanguageContext';
import { salonService } from '../../services/salonService';
import { toSlug } from '../../utils/slug';
import { Reveal, Eyebrow } from './ui';

export default function SalonShowcase() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const navigate = useNavigate();

  const { language: lang } = useLanguage();
  const [salons, setSalons] = useState([]);
  const [salonsLoading, setSalonsLoading] = useState(true);
  const [salonSearch, setSalonSearch] = useState("");
  const [revealedPhones, setRevealedPhones] = useState({});
  const [salonError, setSalonError] = useState(false);

  const isAr = lang === "ar";

  const salonCarouselRef = useRef(null);

  const fetchSalons = useCallback(async () => {
    setSalonsLoading(true);
    setSalonError(false);

    try {
      const data = await salonService.getAllPublicSalons();
      setSalons(Array.isArray(data) ? data : []);
    } catch (error) {
      console.error("Error fetching salons:", error);
      setSalonError(true);
      setSalons([]);
    } finally {
      setSalonsLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchSalons();
  }, [fetchSalons]);

  const scrollSalons = useCallback(
    (direction) => {
      const el = salonCarouselRef.current;
      if (!el) return;

      const amount = Math.min(el.clientWidth * 0.78, 760);
      const rtl = isAr;
      const signed = direction === "next" ? amount : -amount;

      el.scrollBy({
        left: rtl ? -signed : signed,
        behavior: "smooth",
      });
    },
    [isAr]
  );

  const handleRevealPhone = (salonId) => {
    if (!user) {
      navigate("/login?redirect=salons");
      return;
    }

    setRevealedPhones((prev) => ({
      ...prev,
      [salonId]: true,
    }));
  };

  const filteredSalons = salons.filter((salon) => {
    const q = salonSearch.trim().toLowerCase();
    if (!q) return true;

    return (
      salon.name?.toLowerCase().includes(q) ||
      salon.nameAr?.includes(salonSearch.trim()) ||
      salon.city?.toLowerCase().includes(q) ||
      salon.cityAr?.includes(salonSearch.trim()) ||
      salon.address?.toLowerCase().includes(q)
    );
  });

  const featuredSalons = filteredSalons.slice(0, 8);

  const getSalonName = (salon) =>
    isAr ? salon.nameAr || salon.name : salon.name || salon.nameAr;

  const getSalonCity = (salon) =>
    isAr
      ? salon.cityAr || salon.city || salon.address
      : salon.city || salon.address || salon.cityAr;

  return (
    <section id="salons" className="zy-salon-section">
      <div className="zy-container">
        <Reveal>
          <div className="zy-salon-head">
            <div>
              <Eyebrow>{t("home.carouselEyebrow")}</Eyebrow>
              <h2 className="zy-display zy-salon-title">
                {t("home.carouselTitle")}
              </h2>
              <p className="zy-salon-sub">
                {t(
                  "home.carouselSub",
                  "Discover salons already on ZAYNA and book with confidence."
                )}
              </p>
            </div>

            <div className="zy-salon-actions">
              <button
                type="button"
                className="zy-circle-btn zy-focus"
                onClick={() => scrollSalons("prev")}
                aria-label={t("common.previous", "Previous")}
              >
                <FiChevronLeft size={17} />
              </button>
              <button
                type="button"
                className="zy-circle-btn zy-focus"
                onClick={() => scrollSalons("next")}
                aria-label={t("common.next", "Next")}
              >
                <FiChevronRight size={17} />
              </button>
            </div>
          </div>
        </Reveal>

        <div className="zy-salon-toolbar">
          <div className="zy-search">
            <FiSearch size={15} />
            <input
              value={salonSearch}
              onChange={(e) => setSalonSearch(e.target.value)}
              placeholder={t("common.search")}
              aria-label={t("common.search")}
            />
          </div>

          {!salonsLoading && !salonError && (
            <span className="zy-salon-count">
              {filteredSalons.length}{" "}
              {t("home.salonCountLabel", "salons available")}
            </span>
          )}
        </div>

        {salonsLoading ? (
          <div className="zy-salon-scroll" aria-label={t("home.loadingSalons")}>
            {Array.from({ length: 4 }).map((_, index) => (
              <div className="zy-skeleton" key={index} />
            ))}
          </div>
        ) : salonError ? (
          <div className="zy-empty">
            <p style={{ marginTop: 0 }}>
              {t(
                "home.salonLoadError",
                "We couldn't load salons right now. Please try again."
              )}
            </p>
            <button
              type="button"
              className="zy-btn zy-secondary"
              onClick={fetchSalons}
            >
              {t("common.retry", "Try again")}
            </button>
          </div>
        ) : filteredSalons.length === 0 ? (
          <div className="zy-empty">
            <FiSearch size={22} />
            <p>
              {t("common.noData", "No salons found")}
            </p>
          </div>
        ) : (
          <div ref={salonCarouselRef} className="zy-salon-scroll">
            {featuredSalons.map((salon) => {
              const isActive = salon.isActive === true;
              const name = getSalonName(salon);
              const city = getSalonCity(salon);
              const detailUrl = `/salons/${toSlug(
                salon.city || "muscat"
              )}/${toSlug(salon.name || salon.nameAr)}-${salon.id}`;

              return (
                <article className="zy-salon-card" key={salon.id}>
                  <div className="zy-salon-image">
                    {salon.photoUrl ? (
                      <img src={salon.photoUrl} alt={name} loading="lazy" />
                    ) : (
                      <div className="zy-salon-placeholder">
                        <FiScissors />
                      </div>
                    )}

                    <span className={`zy-status ${isActive ? "verified" : "unclaimed"}`}>
                      {isActive
                        ? t("salon.verified", "Verified")
                        : t("salon.unclaimed", "Call to Book")}
                    </span>
                  </div>

                  <div className="zy-salon-body">
                    <Link to={detailUrl} className="zy-salon-name">
                      {name}
                    </Link>

                    {city && (
                      <div className="zy-salon-location">
                        <FiMapPin size={13} />
                        <span>{city}</span>
                      </div>
                    )}

                    <div className="zy-salon-meta">
                      <span className="zy-verified-pill">
                        {isActive
                          ? t("home.bookable", "Online booking")
                          : t("salon.callToBook", "Call to book")}
                      </span>

                      {salon.rating != null && (
                        <span className="zy-rating">
                          <FiStar size={12} fill="currentColor" />
                          {Number(salon.rating).toFixed(1)}
                          {salon.reviews != null && ` (${salon.reviews})`}
                        </span>
                      )}
                    </div>

                    {salon.phone && (
                      <div
                        className="zy-phone"
                        onClick={() => handleRevealPhone(salon.id)}
                        role="button"
                        tabIndex={0}
                        onKeyDown={(e) => {
                          if (e.key === "Enter" || e.key === " ") {
                            handleRevealPhone(salon.id);
                          }
                        }}
                      >
                        <FiPhone size={13} />
                        {!user ? (
                          <span>
                            ***** {t("auth.loginToView")}
                          </span>
                        ) : revealedPhones[salon.id] ? (
                          <span style={{ fontWeight: 700 }}>{salon.phone}</span>
                        ) : (
                          <span>***** {t("salon.clickToShowNumber")}</span>
                        )}
                      </div>
                    )}

                    <div className="zy-salon-footer">
                      <div>
                        <span className="zy-owner-label">
                          {t("salon.areYouTheOwner")}
                        </span>

                        {!isActive ? (
                          <Link
                            to={`/claim/${salon.id}`}
                            className="zy-owner-link"
                          >
                            {t("salon.claim")}
                          </Link>
                        ) : (
                          <span className="zy-owner-link">
                            {t("salon.bookNow")}
                          </span>
                        )}
                      </div>

                      <Link to={detailUrl} className="zy-owner-link">
                        {t("common.viewDetails", "View Details")}
                        <FiArrowRight
                          size={11}
                          style={{
                            marginInlineStart: 4,
                            verticalAlign: "middle",
                          }}
                        />
                      </Link>
                    </div>
                  </div>
                </article>
              );
            })}
          </div>
        )}

        {!salonsLoading && !salonError && salons.length > featuredSalons.length && (
          <div style={{ textAlign: "center", marginTop: 24 }}>
            <Link to="/salons" className="zy-btn zy-secondary zy-focus">
              {t("home.viewAllSalons", "Explore all salons")}
              <FiArrowRight size={14} />
            </Link>
          </div>
        )}
      </div>
    </section>
  );
}
