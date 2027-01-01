// ============================================
// src/components/common/Layout.jsx
// ============================================
import React from 'react';
import Navbar from './Navbar';
import { useLanguage } from '../../contexts/LanguageContext';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import EmailVerificationBanner from './EmailVerificationBanner';

const Layout = ({ children }) => {
  const { direction } = useLanguage();
  const { user } = useAuth();
  // Owners and admins have a floating sidebar button under the navbar: keep page titles clear of it.
  const hasSidebar = user?.role === ROLES.SALON || user?.role === ROLES.ADMIN;

  return (
    <div dir={direction} className="min-h-screen bg-background">
      <Navbar />
      <main className={`container mx-auto px-4 pb-24 ${hasSidebar ? 'pt-40' : 'pt-24'}`}>
        <EmailVerificationBanner />
        {children}
      </main>
    </div>
  );
};

export default Layout;