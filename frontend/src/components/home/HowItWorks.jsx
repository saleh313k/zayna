import { useTranslation } from 'react-i18next';
import { FiCalendar, FiCheck, FiSearch } from 'react-icons/fi';
import { Reveal, Eyebrow } from './ui';

export default function HowItWorks() {
  const { t } = useTranslation();
  return (
    <section id="how-it-works" className="zy-section">
      <div className="zy-container">
        <Reveal>
          <div className="zy-section-head">
            <Eyebrow>{t("home.workflowEyebrow", "Simple by design")}</Eyebrow>
            <h2 className="zy-display zy-section-title">
              {t("home.workflowTitle", "From discovery to confirmed appointment")}
            </h2>
            <p className="zy-section-sub">
              {t(
                "home.workflowSub",
                "The entire journey is designed to remove friction for both sides of the marketplace."
              )}
            </p>
          </div>
        </Reveal>

        <div className="zy-workflow">
          {[
            [
              "01",
              FiSearch,
              t("home.workflow1Title", "Find the right salon"),
              t(
                "home.workflow1Body",
                "Search by salon, location and availability without jumping between platforms."
              ),
            ],
            [
              "02",
              FiCalendar,
              t("home.workflow2Title", "Choose a real time"),
              t(
                "home.workflow2Body",
                "See available appointments and select the time that works for you."
              ),
            ],
            [
              "03",
              FiCheck,
              t("home.workflow3Title", "Get it confirmed"),
              t(
                "home.workflow3Body",
                "Your booking is organized, remembered and easy to manage."
              ),
            ],
          ].map(([number, Icon, title, body], index) => (
            <Reveal key={number} delay={index * 90}>
              <div className="zy-step">
                <span className="zy-step-number">{number}</span>
                <div style={{ marginBottom: 13, color: "var(--zy-copper)" }}>
                  <Icon size={20} />
                </div>
                <h3>{title}</h3>
                <p>{body}</p>
              </div>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}
