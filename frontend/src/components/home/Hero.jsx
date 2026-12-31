import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FiArrowRight, FiCalendar, FiCheck, FiGrid, FiScissors, FiTrendingUp, FiUsers } from 'react-icons/fi';
import { Reveal, Lattice } from './ui';

export default function Hero() {
  const { t } = useTranslation();
  return (
    <section className="zy-hero">
      <div className="zy-hero-bg">
        <Lattice opacity={0.07} />
      </div>

      <div className="zy-container zy-hero-grid">
        <Reveal>
          <div>
            <div className="zy-badge">
              <span className="zy-badge-dot" />
              {t("home.badge")}
            </div>

            <h1 className="zy-display zy-hero-title">
              {t("home.heroTitle1")}
              <br />
              <span>{t("home.heroTitle2")}</span>
            </h1>

            <p className="zy-hero-copy">{t("home.heroSub")}</p>

            <div className="zy-hero-actions">
              <a href="#salons" className="zy-btn zy-primary zy-focus">
                {t("home.heroCtaPrimary")}
                <FiArrowRight size={15} />
              </a>

              <Link to="/register" state={{ role: "salon" }} className="zy-btn zy-secondary zy-focus">
                {t("home.heroCtaSecondary")}
              </Link>
            </div>

            <div className="zy-stats">
              {[
                t("home.heroStat1", { returnObjects: true }),
                t("home.heroStat2", { returnObjects: true }),
                t("home.heroStat3", { returnObjects: true }),
              ].map(([num, label], index) => (
                <div key={index}>
                  <div className="zy-display zy-stat-number">{num}</div>
                  <div className="zy-stat-label">{label}</div>
                </div>
              ))}
            </div>
          </div>
        </Reveal>

        <Reveal delay={120}>
          <div className="zy-product-preview" role="img" aria-label={t("home.preview.label")}>
            <div className="zy-dashboard">
              <div className="zy-dashboard-top">
                <div className="zy-dashboard-brand">
                  <span className="zy-dashboard-dot" />
                  ZAYNA BUSINESS
                </div>
                <div className="zy-dashboard-user" />
              </div>

              <div className="zy-dashboard-body">
                <aside className="zy-dashboard-side">
                  <div className="zy-side-logo">
                    <FiScissors size={14} />
                  </div>

                  <div className="zy-side-item active">
                    <FiGrid size={14} />
                    {t("home.preview.dashboard")}
                  </div>
                  <div className="zy-side-item">
                    <FiCalendar size={14} />
                    {t("home.preview.bookings")}
                  </div>
                  <div className="zy-side-item">
                    <FiUsers size={14} />
                    {t("home.preview.clients")}
                  </div>
                  <div className="zy-side-item">
                    <FiTrendingUp size={14} />
                    {t("home.preview.reports")}
                  </div>
                </aside>

                <div className="zy-dashboard-main">
                  <div className="zy-mini-heading">
                    <strong>{t("home.preview.overview")}</strong>
                    <span>{t("home.preview.date")}</span>
                  </div>

                  <div className="zy-kpis">
                    <div className="zy-kpi">
                      <small>{t("home.preview.bookings")}</small>
                      <strong>42</strong>
                      <em>+18.4%</em>
                    </div>
                    <div className="zy-kpi">
                      <small>{t("home.preview.clients")}</small>
                      <strong>128</strong>
                      <em>+9.2%</em>
                    </div>
                    <div className="zy-kpi">
                      <small>{t("home.preview.revenue")}</small>
                      <strong>1.84K</strong>
                      <em>+12.8%</em>
                    </div>
                  </div>

                  <div className="zy-calendar">
                    <div className="zy-calendar-head">
                      <span>{t("home.preview.schedule")}</span>
                      <span>{t("home.preview.today")}</span>
                    </div>

                    <div className="zy-calendar-row">
                      {[
                        ["09:00", "Sara"],
                        ["10:30", "Mona"],
                        ["12:00", "Open"],
                        ["13:30", "Lina"],
                        ["15:00", "Open"],
                        ["16:30", "Noor"],
                        ["09:30", "Open"],
                        ["11:00", "Huda"],
                        ["12:30", "Open"],
                        ["14:00", "Sara"],
                        ["15:30", "Open"],
                        ["17:00", "Mona"],
                      ].map(([time, client], index) => (
                        <div
                          key={`${time}-${index}`}
                          className={`zy-slot ${
                            client === "Open"
                              ? ""
                              : index === 5
                                ? "selected"
                                : "booked"
                          }`}
                        >
                          <strong>{time}</strong>
                          <br />
                          {client === "Open" ? t("home.preview.open") : client}
                        </div>
                      ))}
                    </div>
                  </div>
                </div>
              </div>
            </div>

            <div className="zy-floating-card zy-floating-live">
              <div className="zy-live-row">
                <div className="zy-live-check">
                  <FiCheck size={13} />
                </div>
                <div>
                  <small>{t("home.preview.newBooking")}</small>
                  <strong style={{ fontSize: 11 }}>{t("home.preview.newTime")}</strong>
                </div>
              </div>
            </div>

            <div className="zy-floating-card zy-floating-booking">
              <small>{t("home.preview.confirmed")}</small>
              <strong>{t("home.preview.confirmedTime")}</strong>
            </div>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
