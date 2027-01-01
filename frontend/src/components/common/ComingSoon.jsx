import React from 'react';
import { useTranslation } from 'react-i18next';
import Layout from './Layout';

const ComingSoon = () => {
  const { t } = useTranslation();
  return (
    <Layout>
      <p className="card max-w-xl mx-auto text-center text-gray-600">{t('comingSoon')}</p>
    </Layout>
  );
};

export default ComingSoon;