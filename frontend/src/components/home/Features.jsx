import { useTranslation } from 'react-i18next';
import { FiTrendingUp, FiZap } from 'react-icons/fi';
import { Reveal, Eyebrow } from './ui';

export default function Features() {
  const { t } = useTranslation();
  return (
    <section id="features" className="zy-section">
      <div className="zy-container">
        <Reveal>
          <div className="zy-section-head">
            <Eyebrow>{t("home.sectionFeaturesEyebrow")}</Eyebrow>
            <h2 className="zy-display zy-section-title">
              {t("home.sectionFeaturesTitle")}
            </h2>
            <p className="zy-section-sub">
              {t(
                "home.featuresSectionSub",
                "A complete experience for customers and a focused operating system for salons."
              )}
            </p>
          </div>
        </Reveal>

        <FeatureColumn
          label={t("home.featuresCustomerLabel")}
          items={t("home.featuresCustomer", { returnObjects: true })}
          tone="teal"
        />

        <FeatureColumn
          label={t("home.featuresOwnerLabel")}
          items={t("home.featuresOwner", { returnObjects: true })}
          tone="copper"
        />
      </div>
    </section>
  );
}

function FeatureColumn({ label, items, tone = "teal" }) {
  const isCopper = tone === "copper";
  const Icon = isCopper ? FiTrendingUp : FiZap;

  return (
    <div className="zy-feature-group">
      <div className={`zy-feature-label ${isCopper ? "copper" : ""}`}>
        <i />
        {label}
      </div>

      <div className="zy-feature-grid">
        {Array.isArray(items) &&
          items.map(([title, body], index) => (
            <Reveal key={`${title}-${index}`} delay={index * 70}>
              <div className="zy-card">
                <div className="zy-feature-icon">
                  <Icon size={17} />
                </div>
                <h3 className="zy-feature-title">{title}</h3>
                <p className="zy-feature-body">{body}</p>
              </div>
            </Reveal>
          ))}
      </div>
    </div>
  );
}
