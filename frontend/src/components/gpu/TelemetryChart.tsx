import {
  LineChart,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
  Legend,
} from 'recharts';

export function TelemetryChart({
  data,
  key,
  color,
  unit,
}: {
  data: any[];
  key: string;
  color: string;
  unit?: string;
}) {
  if (!data || data.length === 0) return null;
  return (
    <div className="h-48 w-full">
      <ResponsiveContainer width="100%" height="100%">
        <LineChart data={data as any}>
          <CartesianGrid strokeDasharray="3 3" vertical={false} />
          <XAxis dataKey="timestamp" />
          <YAxis />
          <Tooltip formatter={(value: number) => `${value}${unit ?? ''}`} />
          <Legend />
          <Line type="monotone" dataKey={key} stroke={color} strokeWidth={2} dot={false} />
        </LineChart>
      </ResponsiveContainer>
    </div>
  );
}
