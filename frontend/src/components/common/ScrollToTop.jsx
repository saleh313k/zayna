import { useEffect } from "react";
import { useLocation } from "react-router-dom";

// New page -> top. A link such as /#pricing -> that section, once it has rendered.
export default function ScrollToTop() {
  const { pathname, hash, key } = useLocation();

  useEffect(() => {
    // Fragments that carry tokens (#token=...) are not element ids.
    const id = hash && !hash.includes("=") ? hash.slice(1) : "";
    if (!id) {
      window.scrollTo({ top: 0 });
      return undefined;
    }
    const timer = setTimeout(() => {
      document.getElementById(id)?.scrollIntoView({ behavior: "smooth" });
    }, 50);
    return () => clearTimeout(timer);
  }, [pathname, hash, key]);

  return null;
}