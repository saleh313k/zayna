// Display helpers for public directory entries (PublicSalonDto).
const isArabic = (lang) => Boolean(lang?.startsWith('ar'));

export const listingName = (salon, lang) =>
  (isArabic(lang) ? salon.nameAr || salon.name : salon.name || salon.nameAr) || '';

export const listingCity = (salon, lang) =>
  (isArabic(lang) ? salon.cityAr || salon.city : salon.city || salon.cityAr) || '';

// Bookable listings open their own salon in the booking flow.
export const bookingPath = (salon) => (salon.salonId ? `/book?salonId=${salon.salonId}` : '/book');
