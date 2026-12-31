import { useTranslation } from 'react-i18next';

export default function RouteFallback() {
  const { t } = useTranslation();
  return (
    <div role="status" className="min-h-screen flex items-center justify-center">
      <span className="w-10 h-10 rounded-full border-4 border-primary/20 border-t-primary animate-spin" />
      <span className="sr-only">{t('common.loading')}</span>
    </div>
  );
}
