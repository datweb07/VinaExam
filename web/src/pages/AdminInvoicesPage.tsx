import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api, extractErrorMessage } from '../lib/api';
import type { InvoiceDetailDto, InvoiceSummaryDto, PagedResult } from '../lib/types';

function formatVnd(amount: number): string {
  return `${amount.toLocaleString('vi-VN')} ₫`;
}

export function AdminInvoicesPage() {
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const { data: invoices } = useQuery({
    queryKey: ['invoices'],
    queryFn: async () => (await api.get<PagedResult<InvoiceSummaryDto>>('/invoices?page=1&pageSize=50')).data,
  });

  const activeId = selectedId ?? invoices?.items[0]?.id ?? null;

  const { data: detail } = useQuery({
    queryKey: ['invoice-detail', activeId],
    queryFn: async () => (await api.get<InvoiceDetailDto>(`/invoices/${activeId}`)).data,
    enabled: Boolean(activeId),
  });

  const mockSePayMutation = useMutation({
    mutationFn: async (inv: InvoiceDetailDto) => {
      const amount = Math.min(inv.balanceDue, 1_000_000);
      const refCode = `DEMO${Date.now()}`;
      const { data } = await api.post<{ message: string }>(
        '/webhooks/sepay',
        {
          id: refCode,
          gateway: 'MBBank',
          content: `DEMO CHUYEN KHOAN ${inv.invoiceCode}`,
          transferType: 'in',
          transferAmount: amount,
          referenceCode: refCode,
        },
        { headers: { Authorization: 'Apikey VinaExam-Local-Dev-SePay-Key' } }
      );
      return data.message;
    },
    onSuccess: (msg) => {
      setError(null);
      setNotice(`SePay Webhook: ${msg} (kiểm tra email biên lai tại Mailpit http://localhost:8025)`);
      void queryClient.invalidateQueries({ queryKey: ['invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['invoice-detail', activeId] });
    },
    onError: (err) => setError(extractErrorMessage(err)),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Học phí, Sổ cái bất biến &amp; VietQR</h1>
        <p className="text-sm text-slate-500">Chọn hóa đơn để xem mã VietQR, sổ cái append-only và mô phỏng webhook SePay.</p>
      </div>

      {notice && <div className="rounded-md bg-emerald-50 border border-emerald-200 p-3 text-sm text-emerald-700">{notice}</div>}
      {error && <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>}

      <div className="grid gap-6 lg:grid-cols-2">
        <div className="bg-white rounded-lg border border-slate-200 divide-y divide-slate-200">
          {invoices?.items.map((inv) => (
            <div
              key={inv.id}
              onClick={() => setSelectedId(inv.id)}
              className={`p-4 cursor-pointer transition ${
                activeId === inv.id ? 'bg-indigo-50' : 'hover:bg-slate-50'
              }`}
            >
              <div className="flex justify-between items-start">
                <div>
                  <div className="font-mono font-bold text-indigo-700 text-sm">{inv.invoiceCode}</div>
                  <div className="text-sm font-medium text-slate-900">{inv.studentName}</div>
                  <div className="text-xs text-slate-500">{inv.description}</div>
                </div>
                <span className="px-2 py-0.5 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
                  {inv.status}
                </span>
              </div>
              <div className="mt-2 flex gap-4 text-xs text-slate-600">
                <span>Phải đóng: {formatVnd(inv.netAmount)}</span>
                <span>Đã đóng: {formatVnd(inv.paidAmount)}</span>
                <span className="font-semibold text-red-600">Còn lại: {formatVnd(inv.balanceDue)}</span>
              </div>
            </div>
          ))}
        </div>

        {detail && (
          <div className="bg-white rounded-lg border border-slate-200 p-5 space-y-4">
            <div className="flex justify-between items-start">
              <div>
                <h2 className="font-bold text-slate-900">Hóa đơn {detail.invoiceCode}</h2>
                <div className="text-xs text-slate-500">{detail.studentName} · {detail.studentEmail}</div>
              </div>
              {detail.balanceDue > 0 && (
                <button
                  type="button"
                  onClick={() => mockSePayMutation.mutate(detail)}
                  disabled={mockSePayMutation.isPending}
                  className="px-3 py-1.5 rounded-md bg-emerald-600 text-white text-xs font-medium hover:bg-emerald-700"
                >
                  Mô phỏng SePay (+1tr)
                </button>
              )}
            </div>

            {detail.vietQr && (
              <div className="rounded-lg border border-slate-200 p-4 flex flex-col sm:flex-row items-center gap-4 bg-slate-50">
                <img
                  src={detail.vietQr.qrImageUrl}
                  alt={`VietQR ${detail.invoiceCode}`}
                  className="w-40 h-40 object-contain bg-white rounded border p-1"
                />
                <div className="text-xs space-y-1 text-slate-700">
                  <div className="font-semibold text-sm text-slate-900">Quét mã VietQR thanh toán</div>
                  <div>Ngân hàng: <strong>{detail.vietQr.bankCode}</strong></div>
                  <div>STK: <strong className="font-mono">{detail.vietQr.accountNumber}</strong></div>
                  <div>Chủ TK: <strong>{detail.vietQr.accountName}</strong></div>
                  <div>Số tiền: <strong className="text-indigo-700">{formatVnd(detail.vietQr.amount)}</strong></div>
                  <div>Nội dung CK: <strong className="font-mono text-red-600">{detail.vietQr.transferContent}</strong></div>
                </div>
              </div>
            )}

            <div>
              <div className="text-xs font-semibold text-slate-600 uppercase mb-2">
                Sổ cái bất biến (Append-only Ledger)
              </div>
              <div className="divide-y divide-slate-200 border border-slate-200 rounded-md text-xs">
                {detail.ledgerEntries.map((entry) => (
                  <div key={entry.id} className="p-2.5 flex justify-between gap-2">
                    <div>
                      <span className="font-semibold text-slate-800">{entry.type}</span>
                      {entry.note && <span className="text-slate-500"> — {entry.note}</span>}
                    </div>
                    <span className={`font-mono font-semibold ${entry.signedAmount < 0 ? 'text-emerald-700' : 'text-slate-800'}`}>
                      {entry.signedAmount > 0 ? `+${formatVnd(entry.signedAmount)}` : formatVnd(entry.signedAmount)}
                    </span>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
