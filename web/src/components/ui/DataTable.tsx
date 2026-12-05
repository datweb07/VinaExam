import { ArrowDown, ArrowUp, ArrowUpDown, Search } from 'lucide-react';
import { useMemo, useState, type ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { Input } from './Input';
import { Pagination } from './NavigationPrimitives';
import { EmptyState, Skeleton } from './States';

export interface ColumnDef<T> {
  key: string;
  header: string;
  cell: (row: T) => ReactNode;
  sortValue?: (row: T) => string | number;
  align?: 'left' | 'right' | 'center';
  hideOnMobileCard?: boolean;
}

export interface DataTableProps<T> {
  data: T[];
  columns: ColumnDef<T>[];
  getRowId: (row: T) => string;
  loading?: boolean;
  searchable?: boolean;
  searchPlaceholder?: string;
  searchPredicate?: (row: T, query: string) => boolean;
  pageSize?: number;
  rowActions?: (row: T) => ReactNode;
  onRowClick?: (row: T) => void;
  emptyTitle?: string;
  emptyDescription?: string;
  actionsHeader?: string;
  className?: string;
}

export function DataTable<T>({
  data,
  columns,
  getRowId,
  loading = false,
  searchable = false,
  searchPlaceholder = 'Search...',
  searchPredicate,
  pageSize = 10,
  rowActions,
  onRowClick,
  emptyTitle = 'No data',
  emptyDescription,
  actionsHeader = 'Actions',
  className,
}: DataTableProps<T>) {
  const [query, setQuery] = useState('');
  const [sortKey, setSortKey] = useState<string | null>(null);
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    if (!q) return data;
    return data.filter((row) => {
      if (searchPredicate) return searchPredicate(row, q);
      return JSON.stringify(row).toLowerCase().includes(q);
    });
  }, [data, query, searchPredicate]);

  const sorted = useMemo(() => {
    if (!sortKey) return filtered;
    const col = columns.find((c) => c.key === sortKey);
    if (!col?.sortValue) return filtered;
    const getter = col.sortValue;
    return [...filtered].sort((a, b) => {
      const av = getter(a);
      const bv = getter(b);
      if (av < bv) return sortDir === 'asc' ? -1 : 1;
      if (av > bv) return sortDir === 'asc' ? 1 : -1;
      return 0;
    });
  }, [columns, filtered, sortDir, sortKey]);

  const totalPages = Math.max(1, Math.ceil(sorted.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pageRows = sorted.slice((safePage - 1) * pageSize, safePage * pageSize);

  function toggleSort(key: string) {
    if (sortKey !== key) {
      setSortKey(key);
      setSortDir('asc');
    } else if (sortDir === 'asc') {
      setSortDir('desc');
    } else {
      setSortKey(null);
    }
  }

  if (loading) {
    return (
      <div className={cn('space-y-2', className)}>
        {Array.from({ length: 5 }).map((_, i) => (
          <Skeleton key={i} className="h-11 w-full" />
        ))}
      </div>
    );
  }

  return (
    <div className={cn('space-y-3', className)}>
      {searchable && (
        <div className="max-w-xs">
          <Input
            value={query}
            onChange={(e) => {
              setQuery(e.target.value);
              setPage(1);
            }}
            placeholder={searchPlaceholder}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
      )}

      {pageRows.length === 0 ? (
        <EmptyState title={emptyTitle} description={emptyDescription} />
      ) : (
        <>
          {/* Desktop table */}
          <div className="hidden md:block overflow-x-auto rounded-card border border-border bg-bg">
            <table className="w-full text-left text-ds-sm border-collapse">
              <thead className="sticky top-0 z-10 bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                <tr>
                  {columns.map((col) => {
                    const sortable = Boolean(col.sortValue);
                    const isSorted = sortKey === col.key;
                    return (
                      <th
                        key={col.key}
                        className={cn(
                          'px-4 py-3 whitespace-nowrap',
                          col.align === 'right' && 'text-right',
                          col.align === 'center' && 'text-center'
                        )}
                      >
                        {sortable ? (
                          <button
                            type="button"
                            onClick={() => toggleSort(col.key)}
                            className="inline-flex items-center gap-1 hover:text-fg transition-colors"
                          >
                            <span>{col.header}</span>
                            {isSorted ? (
                              sortDir === 'asc' ? (
                                <ArrowUp className="h-3.5 w-3.5" aria-hidden="true" />
                              ) : (
                                <ArrowDown className="h-3.5 w-3.5" aria-hidden="true" />
                              )
                            ) : (
                              <ArrowUpDown className="h-3.5 w-3.5 opacity-50" aria-hidden="true" />
                            )}
                          </button>
                        ) : (
                          col.header
                        )}
                      </th>
                    );
                  })}
                  {rowActions && <th className="px-4 py-3 text-right whitespace-nowrap">{actionsHeader}</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {pageRows.map((row) => (
                  <tr
                    key={getRowId(row)}
                    onClick={onRowClick ? () => onRowClick(row) : undefined}
                    className={cn(
                      'transition-colors hover:bg-surface',
                      onRowClick && 'cursor-pointer'
                    )}
                  >
                    {columns.map((col) => (
                      <td
                        key={col.key}
                        className={cn(
                          'px-4 py-3 text-fg',
                          col.align === 'right' && 'text-right',
                          col.align === 'center' && 'text-center'
                        )}
                      >
                        {col.cell(row)}
                      </td>
                    ))}
                    {rowActions && (
                      <td className="px-4 py-3 text-right" onClick={(e) => e.stopPropagation()}>
                        {rowActions(row)}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Mobile card list fallback */}
          <div className="md:hidden space-y-2.5">
            {pageRows.map((row) => (
              <div
                key={getRowId(row)}
                onClick={onRowClick ? () => onRowClick(row) : undefined}
                className={cn(
                  'rounded-card border border-border bg-bg p-4 space-y-2',
                  onRowClick && 'cursor-pointer active:bg-surface'
                )}
              >
                {columns
                  .filter((c) => !c.hideOnMobileCard)
                  .map((col) => (
                    <div key={col.key} className="flex items-start justify-between gap-3 text-ds-sm">
                      <span className="text-ds-xs font-medium text-fg-secondary shrink-0">{col.header}</span>
                      <div className="text-right text-fg min-w-0">{col.cell(row)}</div>
                    </div>
                  ))}
                {rowActions && (
                  <div className="pt-2 border-t border-border-subtle flex justify-end" onClick={(e) => e.stopPropagation()}>
                    {rowActions(row)}
                  </div>
                )}
              </div>
            ))}
          </div>

          {totalPages > 1 && (
            <Pagination page={safePage} totalPages={totalPages} onPageChange={setPage} />
          )}
        </>
      )}
    </div>
  );
}
