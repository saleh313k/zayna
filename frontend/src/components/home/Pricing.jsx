import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FiArrowRight, FiCheck } from 'react-icons/fi';
import { Reveal, Eyebrow } from './ui';

export default function Pricing() {
  const { t } = useTranslation();
  const pricingOwnerCard = t('home.pricingOwnerCard', { returnObjects: true });
  const pricingCustomerCard = t('home.pricingCustomerCard', { returnObjects: true });

  return (
    <section id="pricing" className="zy-section">
      <div className="zy-container">
        <Reveal>
          <div className="zy-section-head">
            <Eyebrow>{t("home.pricingEyebrow")}</Eyebrow>
            <h2 className="zy-display zy-section-title">
              {t("home.pricingTitle")}
            </h2>
          </div>
        </Reveal>

        <div className="zy-pricing">
          <Reveal>
            <PriceCard
              label={pricingCustomerCard?.[0]}
              price={pricingCustomerCard?.[1]}
              body={pricingCustomerCard?.[2]}
              dark={false}
              features={[
                t("home.pricingCustomerFeature1", "Find salons"),
                t("home.pricingCustomerFeature2", "Book appointments"),
                t("home.pricingCustomerFeature3", "Manage your bookings"),
              ]}
            />
          </Reveal>

          <Reveal delay={100}>
            <PriceCard
              label={pricingOwnerCard?.[0]}
              price={pricingOwnerCard?.[1]}
              body={pricingOwnerCard?.[2]}
              dark
              features={[
                t("home.pricingOwnerFeature1", "Unlimited bookings"),
                t("home.pricingOwnerFeature2", "Unlimited staff"),
                t("home.pricingOwnerFeature3", "All branches included"),
              ]}
              footer={
                <Link to="/register" state={{ role: "salon" }}
                  className="zy-btn"
                  style={{
                    marginTop: 22,
                    padding: "13px 24px",
                    background: "var(--zy-copper)",
                    color: "#fff",
                  }}
                >
                  {t("home.pricingCtaOwner")}
                  <FiArrowRight size={13} />
                </Link>
              }
            />
          </Reveal>
        </div>

        <Reveal delay={150}>
          <p className="zy-trial">{t("home.pricingTrialNote")}</p>
        </Reveal>
      </div>
    </section>
  );
}

function PriceCard({ label, price, body, dark = false, features = [], footer }) {
  return (
    <div className={`zy-price-card ${dark ? "dark" : "light"}`}>
      <div className="zy-price-label">{label}</div>
      <div className="zy-display zy-price">{price}</div>
      <p>{body}</p>

      {features.length > 0 && (
        <div className="zy-price-list">
          {features.map((feature) => (
            <div key={feature}>
              <FiCheck size={13} />
              <span>{feature}</span>
            </div>
          ))}
        </div>
      )}

      {footer}
    </div>
  );
}
