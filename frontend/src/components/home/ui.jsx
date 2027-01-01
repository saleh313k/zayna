import { useEffect, useRef, useState } from 'react';

function useReveal() {
  const ref = useRef(null);
  const [shown, setShown] = useState(false);

  useEffect(() => {
    const el = ref.current;
    if (!el) return;

    const io = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting) {
          setShown(true);
          io.disconnect();
        }
      },
      { threshold: 0.12 }
    );

    io.observe(el);
    return () => io.disconnect();
  }, []);

  return [ref, shown];
}

export function Reveal({ children, delay = 0, className = "" }) {
  const [ref, shown] = useReveal();

  return (
    <div
      ref={ref}
      className={className}
      style={{
        opacity: shown ? 1 : 0,
        transform: shown ? "translateY(0)" : "translateY(18px)",
        transition: `opacity .65s cubic-bezier(.16,1,.3,1) ${delay}ms, transform .65s cubic-bezier(.16,1,.3,1) ${delay}ms`,
      }}
    >
      {children}
    </div>
  );
}

export function Lattice({ className = "", opacity = 1 }) {
  return (
    <svg
      viewBox="0 0 240 240"
      className={className}
      style={{ opacity }}
      aria-hidden="true"
    >
      <defs>
        <pattern id="zaynaLatticeUnit" width="40" height="40" patternUnits="userSpaceOnUse">
          <path
            d="M20 2 L38 20 L20 38 L2 20 Z"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.1"
          />
          <circle cx="20" cy="20" r="3.2" fill="currentColor" />
        </pattern>
      </defs>
      <rect width="240" height="240" fill="url(#zaynaLatticeUnit)" />
    </svg>
  );
}

export function Eyebrow({ children }) {
  return (
    <span className="zy-eyebrow">
      <span />
      {children}
    </span>
  );
}

export function SectionDivider() {
  return <div className="zy-divider" />;
}
