export function BrandLogo({ size = 28, idPrefix = 'pg' }: { size?: number; idPrefix?: string }) {
  const strokeId = `${idPrefix}-shield-stroke`;
  const fillId = `${idPrefix}-shield-fill`;
  const boltId = `${idPrefix}-bolt`;

  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 36 36"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
      className="shrink-0"
      aria-hidden="true"
    >
      <defs>
        <linearGradient id={strokeId} x1="4" y1="2" x2="32" y2="34" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0.95" />
          <stop offset="100%" stopColor="#A1A1AA" stopOpacity="0.4" />
        </linearGradient>
        <linearGradient id={fillId} x1="18" y1="3" x2="18" y2="33" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0.18" />
          <stop offset="100%" stopColor="#FFFFFF" stopOpacity="0.03" />
        </linearGradient>
        <linearGradient id={boltId} x1="14" y1="8" x2="22" y2="28" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stopColor="#FFFFFF" />
          <stop offset="100%" stopColor="#D4D4D8" />
        </linearGradient>
      </defs>
      <path
        d="M18 2.5L31 8.6V18.8C31 26.2 25.4 31.4 18 33.8C10.6 31.4 5 26.2 5 18.8V8.6L18 2.5Z"
        fill={`url(#${fillId})`}
        stroke={`url(#${strokeId})`}
        strokeWidth="1.45"
        strokeLinejoin="round"
      />
      <path
        d="M19.8 8.8L12.2 19H17.6L16.2 27.2L23.8 17H18.4L19.8 8.8Z"
        fill={`url(#${boltId})`}
      />
    </svg>
  );
}
