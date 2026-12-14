import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ShieldAlert } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, Input, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { CreateTenantResult } from '../shared/types';

interface CreateTenantDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onCreated: (inviteLink: string | null) => void;
}

export function CreateTenantDialog({ open, onOpenChange, onCreated }: CreateTenantDialogProps) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [name, setName] = useState('');
  const [slug, setSlug] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [maxUsers, setMaxUsers] = useState('500');
  const [maxStorageMb, setMaxStorageMb] = useState('1024');
  const [initialAdminEmail, setInitialAdminEmail] = useState('');
  const [initialAdminName, setInitialAdminName] = useState('');

  const createMutation = useMutation({
    mutationFn: async () => {
      const { data } = await api.post<CreateTenantResult>('/platform/tenants', {
        name: name.trim(),
        slug: slug.trim().toLowerCase(),
        contactEmail: contactEmail.trim() || null,
        maxUsers: Number(maxUsers) || 500,
        maxStorageBytes: (Number(maxStorageMb) || 1024) * 1024 * 1024,
        initialAdminEmail: initialAdminEmail.trim() || null,
        initialAdminName: initialAdminName.trim() || null,
        publicBaseUrl: window.location.origin,
      });
      return data;
    },
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onOpenChange(false);
      setName('');
      setSlug('');
      setContactEmail('');
      setInitialAdminEmail('');
      setInitialAdminName('');
      onCreated(res.initialAdminInviteLink ?? null);
      toast({
        tone: 'success',
        title: isEn ? 'Organization created successfully.' : 'Đã tạo trung tâm mới thành công.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    createMutation.mutate();
  }

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      title={isEn ? 'Create New Organization' : 'Tạo trung tâm mới'}
    >
      <form onSubmit={handleSubmit} className="space-y-4">
        <Input
          label={isEn ? 'Organization name' : 'Tên trung tâm'}
          required
          value={name}
          onChange={(e) => setName(e.target.value)}
          placeholder="Horizon English Center"
        />
        <Input
          label={isEn ? 'Slug (URL identifier)' : 'Mã định danh (slug)'}
          required
          value={slug}
          onChange={(e) => setSlug(e.target.value.toLowerCase())}
          placeholder="horizon"
        />
        <Input
          label={isEn ? 'Contact email' : 'Email liên hệ'}
          type="email"
          value={contactEmail}
          onChange={(e) => setContactEmail(e.target.value)}
          placeholder="contact@horizon.edu.vn"
        />
        <div className="grid grid-cols-2 gap-3">
          <Input
            label={isEn ? 'Max users' : 'Giới hạn người dùng'}
            type="number"
            min={1}
            value={maxUsers}
            onChange={(e) => setMaxUsers(e.target.value)}
          />
          <Input
            label={isEn ? 'Max storage (MB)' : 'Dung lượng tối đa (MB)'}
            type="number"
            min={10}
            value={maxStorageMb}
            onChange={(e) => setMaxStorageMb(e.target.value)}
          />
        </div>
        <div className="border-t border-border pt-3 space-y-3">
          <p className="text-ds-xs font-medium text-fg-secondary flex items-center gap-1.5">
            <ShieldAlert className="h-3.5 w-3.5" aria-hidden="true" />
            {isEn ? 'Invite first center Admin (optional)' : 'Gửi thư mời Admin đầu tiên (tùy chọn)'}
          </p>
          <Input
            label={isEn ? 'Initial Admin email' : 'Email Admin đầu tiên'}
            type="email"
            value={initialAdminEmail}
            onChange={(e) => setInitialAdminEmail(e.target.value)}
            placeholder="admin@horizon.edu.vn"
          />
          <Input
            label={isEn ? 'Initial Admin name' : 'Họ tên Admin'}
            value={initialAdminName}
            onChange={(e) => setInitialAdminName(e.target.value)}
            placeholder="Nguyễn Văn A"
          />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <Button type="button" variant="secondary" onClick={() => onOpenChange(false)}>
            {isEn ? 'Cancel' : 'Hủy'}
          </Button>
          <Button type="submit" loading={createMutation.isPending}>
            {isEn ? 'Create Organization' : 'Tạo trung tâm'}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
