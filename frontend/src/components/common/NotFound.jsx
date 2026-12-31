import React from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Layout from './Layout';

const NotFound = () => {
  const { t } = useTranslation();
  return (
    <Layout>
      <div className="max-w-xl mx-auto card text-center py-12">
        <h1 className="text-2xl text-primary mb-2">{t('notFound.title')}</h1>
        <p className="text-gray-600 mb-6">{t('notFound.body')}</p>
        <Link to="/" className="btn-primary inline-block">{t('notFound.home')}</Link>
      </div>
    </Layout>
  );
};

export default NotFound;
