// ============================================
// src/components/common/Navbar.jsx
// ============================================
import React, { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../contexts/AuthContext';
import { ROLES } from '../../constants/roles';
import LanguageSwitcher from './LanguageSwitcher';
import MainMenu from './MainMenu';
import NotificationBell from './NotificationBell';
import { FiUser, FiMenu, FiX } from 'react-icons/fi';
import Logo from '@/assets/img/logo.png';

// Only links to routes that exist and that this role may open.
const accountLinks = (role) => {
  if (role === ROLES.ADMIN) return [['/admin/dashboard', 'nav.dashboard']];
  if (role === ROLES.SALON) {
    return [['/salon/dashboard', 'nav.dashboard'], ['/salon/appointments', 'nav.bookings'], ['/claims', 'nav.myClaims'], ['/account/password', 'auth.changePasswordLink']];
  }
  return [['/dashboard', 'nav.bookings'], ['/book', 'customer.newBooking'], ['/profile', 'nav.profile'], ['/claims', 'nav.myClaims']];
};

const Navbar = () => {
  const { t } = useTranslation();
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const { pathname, hash } = useLocation();
  const [menu, setMenu] = useState(null); // null | 'mobile' | 'account'
  const navRef = useRef(null);

  useEffect(() => { setMenu(null); }, [pathname, hash]);

  useEffect(() => {
    if (!menu) return undefined;
    const onDown = (e) => { if (!navRef.current?.contains(e.target)) setMenu(null); };
    const onKey = (e) => { if (e.key === 'Escape') setMenu(null); };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onDown);
      document.removeEventListener('keydown', onKey);
    };
  }, [menu]);

  const signOut = () => {
    setMenu(null);
    navigate('/', { replace: true });
    logout();
  };

  const toggle = (name) => setMenu((current) => (current === name ? null : name));

  return (
    <nav ref={navRef} className="bg-white shadow-md fixed top-0 left-0 right-0 z-50">
      <div className="container mx-auto px-4">
        <div className="flex items-center justify-between gap-3 h-20">
          <Link to="/" className="flex items-center shrink-0">
            <img src={Logo} alt="ZAYNA" className="h-10 sm:h-14 w-auto object-contain" />
          </Link>

          <MainMenu className="hidden lg:flex items-center gap-7" />

          <div className="flex items-center gap-3 sm:gap-4">
            <LanguageSwitcher />

            {!user && (
              <>
                <Link to="/login" className="hidden sm:block text-text hover:text-primary">{t('nav.login')}</Link>
                <Link to="/register" className="hidden sm:block btn-primary text-center">{t('nav.getStarted')}</Link>
              </>
            )}

            {user && (
              <>
                <NotificationBell />
                <div className="relative">
                  <button
                    type="button"
                    className="p-2 text-2xl text-text"
                    aria-label={t('nav.account')}
                    aria-expanded={menu === 'account'}
                    onClick={() => toggle('account')}
                  >
                    <FiUser />
                  </button>
                  {menu === 'account' && (
                    <div className="absolute end-0 top-full mt-2 w-56 bg-white border border-gray-200 rounded-xl shadow-xl z-50 px-5 py-3">
                      {user.fullName && <p className="py-2 text-sm font-semibold truncate">{user.fullName}</p>}
                      {accountLinks(user.role).map(([to, key]) => (
                        <Link key={to} to={to} onClick={() => setMenu(null)} className="block py-2 text-text hover:text-primary">
                          {t(key)}
                        </Link>
                      ))}
                      <button type="button" onClick={signOut} className="block w-full text-start py-2 mt-1 border-t text-red-600">
                        {t('nav.logout')}
                      </button>
                    </div>
                  )}
                </div>
              </>
            )}

            <button
              type="button"
              className="lg:hidden p-2 text-2xl text-text"
              aria-label={t('nav.menu')}
              aria-expanded={menu === 'mobile'}
              onClick={() => toggle('mobile')}
            >
              {menu === 'mobile' ? <FiX /> : <FiMenu />}
            </button>
          </div>
        </div>

        {menu === 'mobile' && (
          <div className="lg:hidden border-t py-3 max-h-[calc(100vh-5rem)] overflow-y-auto">
            <MainMenu onNavigate={() => setMenu(null)} />
            {!user && (
              <div className="flex gap-3 pt-3 border-t mt-2">
                <Link to="/login" className="btn-outline flex-1 text-center">{t('nav.login')}</Link>
                <Link to="/register" className="btn-primary flex-1 text-center">{t('nav.getStarted')}</Link>
              </div>
            )}
          </div>
        )}
      </div>
    </nav>
  );
};

export default Navbar;
