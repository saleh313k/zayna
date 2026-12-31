// ============================================
// src/components/common/MainMenu.jsx
// Landing-page links, shared by the desktop bar and the mobile menu.
// ============================================
import React from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';

const LINKS = [
  ['/', 'nav.home'],
  ['/salons', 'nav.findASalon'],
  ['/#how-it-works', 'nav.howItWorks'],
  ['/#cta-split', 'nav.forSalonOwners'],
  ['/#pricing', 'nav.pricing'],
];

const MainMenu = ({ className = '', onNavigate }) => {
  const { t } = useTranslation();

  return (
    <div className={className}>
      {LINKS.map(([to, key]) => (
        <Link key={to} to={to} onClick={onNavigate} className="block py-2 text-text hover:text-primary">
          {t(key)}
        </Link>
      ))}
    </div>
  );
};

export default MainMenu;