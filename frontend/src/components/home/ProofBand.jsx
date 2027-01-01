import { useTranslation } from 'react-i18next';
import { FiCalendar, FiClock, FiTrendingUp, FiUsers } from 'react-icons/fi';

export default function ProofBand() {
  const { t } = useTranslation();
  return (
    <section className="zy-proof-band">
      <div className="zy-container zy-proof-inner">
        {[
          [FiCalendar, t("home.proofBooking", "Smart online booking"), t("home.proofBookingSub", "24/7 availability")],
          [FiClock, t("home.proofReminders", "Automated reminders"), t("home.proofRemindersSub", "Fewer no-shows")],
          [FiUsers, t("home.proofClients", "Client management"), t("home.proofClientsSub", "Everything in one place")],
          [FiTrendingUp, t("home.proofInsights", "Business insights"), t("home.proofInsightsSub", "Know what is working")],
        ].map(([Icon, title, subtitle]) => (
          <div className="zy-proof-item" key={title}>
            <div className="zy-proof-icon">
              <Icon size={16} />
            </div>
            <div>
              <strong>{title}</strong>
              <span>{subtitle}</span>
            </div>
          </div>
        ))}
      </div>
    </section>
  );
}
