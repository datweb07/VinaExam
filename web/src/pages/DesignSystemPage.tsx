import { CheckCircle2, Info, MoreVertical, Plus, Sparkles, Trash2, TriangleAlert } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { getContrastRatio } from '../lib/tenantBranding';
import {
  Avatar,
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  Checkbox,
  Chip,
  ConfirmDialog,
  DataTable,
  DatePicker,
  Dialog,
  Drawer,
  DropdownMenu,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Pagination,
  Progress,
  RadioGroup,
  Select,
  Skeleton,
  Stepper,
  Switch,
  Tabs,
  Textarea,
  TimePicker,
  Tooltip,
  useToast,
  type ColumnDef,
} from '../components/ui';

interface SampleRow {
  id: string;
  name: string;
  role: string;
  score: number;
  status: 'Active' | 'Pending';
}

const SAMPLE_ROWS: SampleRow[] = [
  { id: '1', name: 'Nguyen Minh Anh', role: 'Student', score: 9.2, status: 'Active' },
  { id: '2', name: 'Tran Quoc Bao', role: 'Student', score: 7.5, status: 'Active' },
  { id: '3', name: 'Le Thu Ha', role: 'Teacher', score: 10, status: 'Pending' },
];

export function DesignSystemPage() {
  const { t } = useTranslation();
  const { toast } = useToast();

  const [selectVal, setSelectVal] = useState('medium');
  const [checked, setChecked] = useState(true);
  const [switched, setSwitched] = useState(false);
  const [radioVal, setRadioVal] = useState('single');
  const [dialogOpen, setDialogOpen] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [page, setPage] = useState(1);

  const columns: ColumnDef<SampleRow>[] = [
    { key: 'name', header: 'Name', cell: (r) => <span className="font-medium">{r.name}</span>, sortValue: (r) => r.name },
    { key: 'role', header: 'Role', cell: (r) => r.role, sortValue: (r) => r.role },
    { key: 'score', header: 'Score', align: 'right', cell: (r) => <span className="tabular-nums">{r.score}</span>, sortValue: (r) => r.score },
    {
      key: 'status',
      header: 'Status',
      cell: (r) => (
        <Badge tone={r.status === 'Active' ? 'success' : 'warning'} icon={r.status === 'Active' ? <CheckCircle2 className="h-3 w-3" /> : <TriangleAlert className="h-3 w-3" />}>
          {r.status}
        </Badge>
      ),
    },
  ];

  return (
    <div className="space-y-8">
      <div>
        <Breadcrumb items={[{ label: 'Dev' }, { label: t('designSystem.title') }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('designSystem.title')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('designSystem.subtitle')}</p>
      </div>

      {/* Tokens + Dual-Mode Swatches */}
      <Card>
        <CardHeader title={t('designSystem.tokens')} description="Brand palette: Ink #0A070A · Ivory #FDFBFD · Royal #134BCE (Dark Royal #6B97F7)" />
        <div className="mt-4 grid grid-cols-2 sm:grid-cols-4 lg:grid-cols-6 gap-3">
          {[
            ['--bg', 'bg-bg'],
            ['--surface', 'bg-surface'],
            ['--border-strong', 'bg-border-strong'],
            ['--primary', 'bg-primary'],
            ['--accent', 'bg-accent'],
            ['--accent-solid', 'bg-accent-solid'],
            ['--accent-bg', 'bg-accent-bg'],
            ['--success', 'bg-success'],
            ['--warning', 'bg-warning'],
            ['--danger', 'bg-danger'],
          ].map(([name, bg]) => (
            <div key={name} className="rounded-control border border-border p-2.5 space-y-2">
              <div className={`h-10 rounded ${bg} border border-border-subtle`} />
              <div className="text-ds-xs font-mono text-fg-secondary">{name}</div>
            </div>
          ))}
        </div>

        {/* Live WCAG Contrast Audit Table */}
        <div className="mt-6 overflow-x-auto">
          <table className="w-full text-left text-ds-xs border-collapse">
            <thead>
              <tr className="border-b border-border text-fg-secondary">
                <th className="py-2 pr-3 font-medium">Token Pair</th>
                <th className="py-2 px-3 font-medium">Threshold</th>
                <th className="py-2 px-3 font-medium">Light (#FDFBFD)</th>
                <th className="py-2 pl-3 font-medium">Dark (#0A070A)</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border-subtle font-mono">
              {[
                ['text / bg', 4.5, '#0A070A', '#FDFBFD', '#F2EFF3', '#0A070A'],
                ['text-secondary / bg', 4.5, '#5B5560', '#FDFBFD', '#A39DA8', '#0A070A'],
                ['text-secondary / surface', 4.5, '#5B5560', '#F5F3F6', '#A39DA8', '#141115'],
                ['accent / bg', 4.5, '#134BCE', '#FDFBFD', '#6B97F7', '#0A070A'],
                ['accent / surface', 4.5, '#134BCE', '#F5F3F6', '#6B97F7', '#141115'],
                ['accent-solid-fg / accent-solid', 4.5, '#FFFFFF', '#134BCE', '#FFFFFF', '#134BCE'],
                ['primary-fg / primary', 4.5, '#FDFBFD', '#0A070A', '#0A070A', '#F2EFF3'],
                ['success / bg', 4.5, '#137333', '#FDFBFD', '#81C995', '#0A070A'],
                ['warning / bg', 4.5, '#B45309', '#FDFBFD', '#FDD663', '#0A070A'],
                ['danger / bg', 4.5, '#C5221F', '#FDFBFD', '#F28B82', '#0A070A'],
                ['danger-fg / danger', 4.5, '#FFFFFF', '#C5221F', '#0A070A', '#F28B82'],
                ['border-strong / bg (UI)', 3.0, '#8A8490', '#FDFBFD', '#7A7380', '#0A070A'],
              ].map(([label, min, lFg, lBg, dFg, dBg]) => {
                const lRatio = Math.round(getContrastRatio(lFg as string, lBg as string) * 100) / 100;
                const dRatio = Math.round(getContrastRatio(dFg as string, dBg as string) * 100) / 100;
                return (
                  <tr key={label as string}>
                    <td className="py-2 pr-3 font-sans text-fg">{label as string}</td>
                    <td className="py-2 px-3 text-fg-secondary">≥ {min as number}:1</td>
                    <td className="py-2 px-3">
                      <Badge tone={lRatio >= (min as number) ? 'success' : 'danger'}>{lRatio}:1</Badge>
                    </td>
                    <td className="py-2 pl-3">
                      <Badge tone={dRatio >= (min as number) ? 'success' : 'danger'}>{dRatio}:1</Badge>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </Card>

      {/* Buttons */}
      <Card>
        <CardHeader title={t('designSystem.buttons')} />
        <div className="mt-4 flex flex-wrap items-center gap-3">
          <Button variant="primary" leftIcon={<Plus className="h-4 w-4" />}>Primary</Button>
          <Button variant="accent" leftIcon={<Sparkles className="h-4 w-4" />}>Accent CTA</Button>
          <Button variant="secondary">Secondary</Button>
          <Button variant="text">Text button</Button>
          <Button variant="danger" leftIcon={<Trash2 className="h-4 w-4" />}>Danger</Button>
          <Button variant="primary" loading>Loading</Button>
          <Tooltip content="More actions">
            <IconButton aria-label="More actions" variant="bordered">
              <MoreVertical className="h-4 w-4" />
            </IconButton>
          </Tooltip>
        </div>
      </Card>

      {/* Form Controls */}
      <Card>
        <CardHeader title={t('designSystem.inputs')} />
        <div className="mt-4 grid gap-4 md:grid-cols-2">
          <Input label="Email" placeholder="name@example.com" hint="Work or school email address" />
          <Input label="Validation error" defaultValue="invalid" error="Invalid format" />
          <Select
            label="Difficulty"
            value={selectVal}
            onValueChange={setSelectVal}
            options={[
              { value: 'easy', label: 'Easy' },
              { value: 'medium', label: 'Medium' },
              { value: 'hard', label: 'Hard' },
            ]}
          />
          <div className="grid grid-cols-2 gap-3">
            <DatePicker label="Date" />
            <TimePicker label="Time" />
          </div>
          <Textarea label="Notes" placeholder="Write additional notes..." className="md:col-span-2" />
          <div className="space-y-3">
            <Checkbox checked={checked} onCheckedChange={setChecked} label="Shuffle questions" description="Randomize order per student" />
            <Switch checked={switched} onCheckedChange={setSwitched} label="Email notifications" description="Send receipt after submission" />
          </div>
          <RadioGroup
            value={radioVal}
            onValueChange={setRadioVal}
            options={[
              { value: 'single', label: 'Single choice' },
              { value: 'multiple', label: 'Multiple choice' },
            ]}
          />
        </div>
      </Card>

      {/* Feedback & Navigation */}
      <Card>
        <CardHeader title={t('designSystem.feedback')} />
        <div className="mt-4 space-y-5">
          <div className="flex flex-wrap items-center gap-2">
            <Badge tone="neutral">Neutral</Badge>
            <Badge tone="accent" icon={<Sparkles className="h-3 w-3" />}>Accent</Badge>
            <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>Success</Badge>
            <Badge tone="warning" icon={<TriangleAlert className="h-3 w-3" />}>Warning</Badge>
            <Badge tone="danger">Danger</Badge>
            <Badge tone="info" icon={<Info className="h-3 w-3" />}>Info</Badge>
            <Chip label="Filter chip" selected />
            <Chip label="Removable" onRemove={() => {}} />
          </div>

          <div className="flex items-center gap-3">
            <Avatar name="Nguyen Van A" size="sm" />
            <Avatar name="Tran Thi B" size="md" />
            <Avatar name="Le Hoang C" size="lg" />
          </div>

          <Progress value={68} label="Exam completion" tone="info" />

          <Stepper
            currentStep={1}
            steps={[
              { label: 'Setup', description: 'Basic info' },
              { label: 'Matrix', description: 'Question rules' },
              { label: 'Publish', description: 'Open to students' },
            ]}
          />

          <Tabs
            items={[
              { value: 'tab1', label: 'Overview', content: <Skeleton className="h-12 w-full" /> },
              { value: 'tab2', label: 'Empty State', content: <EmptyState title="No items yet" description="Create your first item to get started." /> },
              { value: 'tab3', label: 'Error State', content: <ErrorState title="Failed to load" description="Network request timed out." onRetry={() => {}} /> },
            ]}
          />

          <Pagination page={page} totalPages={5} onPageChange={setPage} />
        </div>
      </Card>

      {/* Overlays */}
      <Card>
        <CardHeader title={t('designSystem.overlays')} />
        <div className="mt-4 flex flex-wrap gap-3">
          <Button variant="secondary" onClick={() => setDialogOpen(true)}>Open Dialog</Button>
          <Button variant="secondary" onClick={() => setConfirmOpen(true)}>Open ConfirmDialog</Button>
          <Button variant="secondary" onClick={() => setDrawerOpen(true)}>Open Drawer</Button>
          <Button
            variant="secondary"
            onClick={() => toast({ tone: 'success', title: 'Saved', description: 'Changes have been saved.' })}
          >
            Trigger Toast
          </Button>
          <DropdownMenu
            trigger={<Button variant="secondary">Dropdown Menu</Button>}
            items={[
              { label: 'Edit item', onSelect: () => {} },
              { label: 'Delete item', destructive: true, separatorBefore: true, onSelect: () => {} },
            ]}
          />
        </div>
      </Card>

      {/* Data Table */}
      <Card>
        <CardHeader title={t('designSystem.dataTable')} />
        <div className="mt-4">
          <DataTable
            data={SAMPLE_ROWS}
            columns={columns}
            getRowId={(r) => r.id}
            searchable
            rowActions={() => (
              <IconButton aria-label="Row actions" size="sm">
                <MoreVertical className="h-4 w-4" />
              </IconButton>
            )}
          />
        </div>
      </Card>

      <Dialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        title="Sample Dialog"
        description="Clean Google-style modal dialog with minimal elevation."
        footer={<Button onClick={() => setDialogOpen(false)}>Done</Button>}
      >
        <p className="text-ds-sm text-fg-secondary">Dialog body content goes here.</p>
      </Dialog>

      <ConfirmDialog
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title="Delete record?"
        description="This action moves the item to trash and can be audited."
        destructive
        onConfirm={() => setConfirmOpen(false)}
      />

      <Drawer open={drawerOpen} onOpenChange={setDrawerOpen} title="Details Drawer">
        <p className="text-ds-sm text-fg-secondary">Drawer content with smooth focus trapping via Radix Dialog.</p>
      </Drawer>
    </div>
  );
}
