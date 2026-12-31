import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FiArrowRight, FiCalendar, FiTrendingUp } from 'react-icons/fi';
import { Reveal, Lattice, Eyebrow } from './ui';

export default function DualCta() {
  const { t } = useTranslation();
  return (
    <section id="cta-split" className="zy-section">
      <div className="zy-container">
        <Reveal>
          <div className="zy-section-head">
            <Eyebrow>{t("home.ctaSplitEyebrow")}</Eyebrow>
            <h2 className="zy-display zy-section-title">
              {t("home.ctaSplitTitle")}
            </h2>
          </div>
        </Reveal>

        <div className="zy-cta-grid">
          <Reveal>
            <div className="zy-cta-card light">
              <div className="zy-cta-icon">
                <FiCalendar size={20} />
              </div>
              <h3 className="zy-display">
                {t("home.ctaCustomerTitle")}
              </h3>
              <p>{t("home.ctaCustomerBody")}</p>
              <a href="#salons" className="zy-btn zy-primary zy-focus">
                {t("home.ctaCustomerButton")}
                <FiArrowRight size={14} />
              </a>
              <div className="zy-cta-pattern">
                <Lattice opacity={1} />
              </div>
            </div>
          </Reveal>

          <Reveal delay={100}>
            <div className="zy-cta-card dark">
              <div className="zy-cta-icon">
                <FiTrendingUp size={20} />
              </div>
              <h3 className="zy-display">
                {t("home.ctaOwnerTitle")}
              </h3>
              <p>{t("home.ctaOwnerBody")}</p>
              <Link to="/register" state={{ role: "salon" }} className="zy-btn" style={{
                padding: "14px 25px",
                background: "var(--zy-copper)",
                color: "#fff",
                boxShadow: "0 15px 30px -18px rgba(192,118,74,.8)",
              }}>
                {t("home.ctaOwnerButton")}
                <FiArrowRight size={14} />
              </Link>
              <div className="zy-cta-pattern">
                <Lattice opacity={1} />
              </div>
            </div>
          </Reveal>
        </div>
      </div>
    </section>
  );
}
