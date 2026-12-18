import { formatVnd } from '../shared/types';

type TrendPoint = { month: string; newTenants: number; paidRevenueVnd: number };

export function PlatformTrendChart({ points, kind, isEn }: {
  points: TrendPoint[];
  kind: 'revenue' | 'tenants';
  isEn: boolean;
}) {
  const isRevenue = kind === 'revenue';
  const label = isRevenue
    ? (isEn ? 'Collected revenue' : 'Doanh thu thực thu')
    : (isEn ? 'New centers' : 'Trung tâm mới');
  const values = points.map((point) => isRevenue ? point.paidRevenueVnd : point.newTenants);
  const min = Math.min(0, ...values);
  const max = Math.max(1, ...values);
  const left = 49;
  const right = 350;
  const top = 12;
  const bottom = 125;
  const step = (right - left) / Math.max(1, points.length);
  const valueY = (value: number) => bottom - ((value - min) / (max - min)) * (bottom - top);
  const coordinates = values.map((value, index) => ({
    x: left + step * (index + 0.5),
    y: valueY(value),
  }));
  const number = new Intl.NumberFormat(isEn ? 'en-US' : 'vi-VN', {
    notation: 'compact',
    maximumFractionDigits: 1,
  });
  const formatValue = (value: number) => isRevenue ? formatVnd(value) : value.toLocaleString(isEn ? 'en-US' : 'vi-VN');

  return <div className="space-y-1.5">
    <h3 className="text-ds-sm font-semibold text-fg">{label}</h3>
    {points.length === 0 ? (
      <p className="text-ds-xs text-fg-secondary">{isEn ? 'No trend data available.' : 'Chưa có dữ liệu xu hướng.'}</p>
    ) : (
      <svg viewBox="0 0 360 151" className="w-full text-fg-secondary" role="img" aria-label={`${label} · ${isEn ? 'six-month trend' : 'xu hướng 6 tháng'}`}>
        {[0, 0.5, 1].map((fraction) => {
          const tick = min + fraction * (max - min);
          const y = valueY(tick);
          return <g key={fraction}>
            <line x1={left} x2={right} y1={y} y2={y} stroke="currentColor" strokeOpacity="0.18" strokeDasharray="3 3" />
            <text x={left - 6} y={y + 3} textAnchor="end" fill="currentColor" fontSize="9">
              {number.format(tick)}{isRevenue ? ' ₫' : ''}
            </text>
          </g>;
        })}
        {isRevenue ? coordinates.map(({ x, y }, index) => <rect
          key={points[index].month}
          x={x - step * 0.27}
          y={Math.min(y, valueY(0))}
          width={step * 0.54}
          height={Math.abs(valueY(0) - y)}
          rx="3"
          fill="#3974e8"
        ><title>{`${points[index].month}: ${formatValue(values[index])}`}</title></rect>) : <>
          <polyline points={coordinates.map(({ x, y }) => `${x},${y}`).join(' ')} fill="none" stroke="#11966b" strokeWidth="2.5" strokeLinejoin="round" strokeLinecap="round" />
          {coordinates.map(({ x, y }, index) => <circle key={points[index].month} cx={x} cy={y} r="3.5" fill="#11966b" stroke="white" strokeWidth="1.5">
            <title>{`${points[index].month}: ${formatValue(values[index])}`}</title>
          </circle>)}
        </>}
        {coordinates.map(({ x }, index) => <text key={points[index].month} x={x} y="142" textAnchor="middle" fill="currentColor" fontSize="10">{points[index].month.slice(5)}</text>)}
      </svg>
    )}
  </div>;
}
