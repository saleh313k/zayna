// ============================================
// src/App.jsx
// ============================================
import React from 'react';
import { BrowserRouter, Routes, Route, Outlet, useLocation } from 'react-router-dom';
import { AuthProvider } from './contexts/AuthContext';
import { GoogleOAuthProvider } from '@react-oauth/google';
import ProtectedRoute from './routes/ProtectedRoute';
import { ROLES } from './constants/roles';
import { LanguageProvider } from './contexts/LanguageContext';
import { ToastContainer } from 'react-toastify';
import 'react-toastify/dist/ReactToastify.css';

// Components
import { OwnerProvider } from './components/salon/OwnerContext';
import NotFound from './components/common/NotFound';
import ScrollToTop from './components/common/ScrollToTop';
import { useTranslation } from 'react-i18next';
import Footer from './components/common/Footer.tsx';
import Home from './components/common/Home.jsx';
import { HelmetProvider } from 'react-helmet-async';
import ErrorBoundary from './components/common/ErrorBoundary';
import Loading from './components/common/RouteFallback';
import { lazy, Suspense } from 'react';

// Each screen is its own chunk, downloaded when first visited.
const Login = lazy(() => import('./components/auth/Login'));
const ForgotPassword = lazy(() => import('./components/auth/ForgotPassword'));
const ResetPassword = lazy(() => import('./components/auth/ResetPassword'));
const ChangePassword = lazy(() => import('./components/auth/ChangePassword'));
const LegalPage = lazy(() => import('./components/legal/LegalPage'));
const VerifyEmail = lazy(() => import('./components/auth/VerifyEmail'));
const WizardRegistration = lazy(() => import('./components/auth/WizardRegistration'));
const CustomerDashboard = lazy(() => import('./components/customer/Dashboard'));
const SalonList = lazy(() => import('./components/customer/SalonList'));
const BookingFlow = lazy(() => import('./components/customer/BookingFlow'));
const BookingDetails = lazy(() => import('./components/customer/BookingDetails'));
const SalonDashboard = lazy(() => import('./components/salon/Dashboard'));
const Appointments = lazy(() => import('./components/salon/Appointments'));
const StylistManagement = lazy(() => import('./components/salon/StylistManagement'));
const SalonServices = lazy(() => import('./components/salon/Services'));
const BranchManagement = lazy(() => import('./components/salon/BranchManagement'));
const SalonSettings = lazy(() => import('./components/salon/SalonSettings'));
const WhatsAppAssistant = lazy(() => import('./components/whatsapp/WhatsAppAssistant'));
const AdminDashboard = lazy(() => import('./components/admin/Dashboard'));
const Reports = lazy(() => import('./components/admin/Reports'));
const Users = lazy(() => import('./components/admin/Users'));
const SalonApprovals = lazy(() => import('./components/admin/SalonApprovals'));
const AdminBookings = lazy(() => import('./components/admin/Bookings'));
const AdminReviews = lazy(() => import('./components/admin/AdminReviews'));
const ComingSoon = lazy(() => import('./components/common/ComingSoon'));
const Sidebar = lazy(() => import('./components/common/Sidebar'));
const ClaimSalon = lazy(() => import('./components/claim/ClaimSalon'));
const MyClaims = lazy(() => import('./components/claim/MyClaims'));
const Claims = lazy(() => import('./components/admin/Claims'));
const ClaimDetail = lazy(() => import('./components/admin/ClaimDetail'));
const SalonDetail = lazy(() => import('./components/customer/SalonDetail'));
const Profile = lazy(() => import('./components/customer/Profile.jsx'));




// Toasts follow the reading direction of the current language.
const Toasts = () => {
  const { i18n } = useTranslation();
  const rtl = i18n.language?.startsWith('ar');
  return (
    <ToastContainer position={rtl ? 'top-left' : 'top-right'} rtl={rtl} autoClose={4000} newestOnTop closeOnClick pauseOnFocusLoss draggable pauseOnHover />
  );
};

const RouteBoundary = ({ children }) => {
  const { pathname } = useLocation();
  return (
    <ErrorBoundary resetKey={pathname}>
      <Suspense fallback={<Loading />}>{children}</Suspense>
    </ErrorBoundary>
  );
};

function App() {
  return (
    <GoogleOAuthProvider clientId={import.meta.env.VITE_GOOGLE_CLIENT_ID || ''}>
      <HelmetProvider>
    <BrowserRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}>
      <LanguageProvider>
        <AuthProvider>
          <div className="App">
            <ScrollToTop />
            <RouteBoundary>
            <Routes>
              {/* Public Routes */}
              <Route path="/home" element={<Home />} />
              <Route path="/login" element={<Login />} />
              <Route path="/register" element={<WizardRegistration />} />
              <Route path="/forgot-password" element={<ForgotPassword />} />
              <Route path="/verify-email" element={<VerifyEmail />} />
              <Route path="/terms" element={<LegalPage doc="terms" />} />
              <Route path="/privacy" element={<LegalPage doc="privacy" />} />
              <Route path="/reset-password" element={<ResetPassword />} />
              <Route path="/salons" element={<SalonList />} />
              <Route path="/salons/:city/:slug" element={<SalonDetail />} />
              <Route path="/comingsoon" element={<ComingSoon />} />
              <Route path="/claim/:salonId" element={<ClaimSalon />} />


              {/* Customer Routes */}
              <Route
                path="/dashboard"
                element={
                  <ProtectedRoute allowedRoles={[ROLES.CUSTOMER]}>
                    <CustomerDashboard />
                  </ProtectedRoute>
                }
              />
              <Route
                path="/account/password"
                element={
                  <ProtectedRoute allowedRoles={[ROLES.CUSTOMER, ROLES.SALON]}>
                    <ChangePassword />
                  </ProtectedRoute>
                }
              />
              <Route
                path="/profile"
                element={
                  <ProtectedRoute allowedRoles={[ROLES.CUSTOMER]}>
                    <Profile />
                  </ProtectedRoute>
                }
              />
              <Route
                path="/book"
                element={
                  <ProtectedRoute allowedRoles={[ROLES.CUSTOMER]}>
                    <BookingFlow />
                  </ProtectedRoute>
                }
              />
              <Route
                path="/booking/:id"
                element={
                  <ProtectedRoute allowedRoles={[ROLES.CUSTOMER]}>
                    <BookingDetails />
                  </ProtectedRoute>
                }
              />

              {/* Salon Routes: one layout route = sidebar + the owner's salon data on EVERY salon page */}
              <Route
                element={
                  <ProtectedRoute allowedRoles={[ROLES.SALON]}>
                    <OwnerProvider>
                      <Sidebar />
                      <Outlet />
                    </OwnerProvider>
                  </ProtectedRoute>
                }
              >
                <Route path="/salon/dashboard" element={<SalonDashboard />} />
                <Route path="/salon/appointments" element={<Appointments />} />
                <Route path="/salon/services" element={<SalonServices />} />
                <Route path="/salon/stylists" element={<StylistManagement />} />
                <Route path="/salon/branches" element={<BranchManagement />} />
                <Route path="/salon/settings" element={<SalonSettings />} />
                <Route path="/salon/whatsapp" element={<WhatsAppAssistant />} />
              </Route>

              {/* Admin Routes: one layout route guarantees the sidebar on EVERY admin page */}
              <Route
                element={
                  <ProtectedRoute allowedRoles={[ROLES.ADMIN]}>
                    <Sidebar />
                    <Outlet />
                  </ProtectedRoute>
                }
              >
                <Route path="/admin/dashboard" element={<AdminDashboard />} />
                <Route path="/admin/salons" element={<SalonApprovals />} />
                <Route path="/admin/users" element={<Users />} />
                <Route path="/admin/bookings" element={<AdminBookings />} />
                <Route path="/admin/reviews" element={<AdminReviews />} />
                <Route path="/admin/reports" element={<Reports />} />
                <Route path="/admin/settings" element={<ComingSoon />} />
              </Route>

              {/* Default Route */}
              <Route path="/" element={<Home/>} />
              <Route path="*" element={<NotFound />} />
              <Route path="/claims" element={<ProtectedRoute allowedRoles={[ROLES.CUSTOMER, ROLES.SALON]}><MyClaims /></ProtectedRoute>} />
              <Route path="/admin/claims" element={<ProtectedRoute allowedRoles={[ROLES.ADMIN]}><Claims /></ProtectedRoute>} />
              <Route path="/admin/claims/:claimId" element={<ProtectedRoute allowedRoles={[ROLES.ADMIN]}><ClaimDetail /></ProtectedRoute>} />
            </Routes>
            </RouteBoundary>

            <Toasts />
          </div>
        </AuthProvider>
      <Footer />
      </LanguageProvider>
    </BrowserRouter>
          </HelmetProvider>
    </GoogleOAuthProvider>
  );
}

export default App;