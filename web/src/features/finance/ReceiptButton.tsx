import { Download } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '../../components/ui';
import { api } from '../../lib/api';
import { saveBlob } from '../../lib/files';
import { useAction } from '../center/shared';

export function ReceiptButton({ invoiceId, entryId, invoiceCode }: { invoiceId: string; entryId: string; invoiceCode: string }) {
  const { t } = useTranslation();
  const download = useAction(async () => {
    const response = await api.get<Blob>(`/invoices/${invoiceId}/payments/${entryId}/receipt.pdf`, { responseType: 'blob' });
    saveBlob(response.data, `receipt-${invoiceCode}.pdf`);
  });
  return (
    <Button type="button" variant="text" size="sm" loading={download.isPending} leftIcon={<Download className="h-3.5 w-3.5" />} onClick={() => download.mutate()}>
      {t('tuition.receipt')}
    </Button>
  );
}
