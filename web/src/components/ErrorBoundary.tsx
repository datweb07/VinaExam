import { AlertTriangle, RefreshCw } from 'lucide-react';
import { Component, type ErrorInfo, type ReactNode } from 'react';
import i18n from '../i18n';

interface ErrorBoundaryProps {
  children: ReactNode;
}

interface ErrorBoundaryState {
  hasError: boolean;
  errorMessage: string | null;
}

/**
 * Top-level React ErrorBoundary catching unexpected render or lazy-chunk failures
 * so users see a friendly recovery screen instead of a blank page.
 */
export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  public override state: ErrorBoundaryState = {
    hasError: false,
    errorMessage: null,
  };

  public static getDerivedStateFromError(error: Error): ErrorBoundaryState {
    return {
      hasError: true,
      errorMessage: error?.message || null,
    };
  }

  public override componentDidCatch(error: Error, info: ErrorInfo): void {
    // Log structured context to console for diagnostics; never expose stack traces to users.
    console.error('[VinaExam ErrorBoundary]', error, info.componentStack);
  }

  private readonly handleReload = () => {
    window.location.reload();
  };

  public override render(): ReactNode {
    if (!this.state.hasError) {
      return this.props.children;
    }

    const title = i18n.t('common.unexpectedErrorTitle', { defaultValue: 'Something went wrong' });
    const description = i18n.t('common.unexpectedErrorDesc', {
      defaultValue: 'The application encountered an unexpected error. Please reload to continue.',
    });
    const reloadLabel = i18n.t('common.reloadPage', { defaultValue: 'Reload page' });

    return (
      <div className="min-h-screen flex items-center justify-center bg-bg px-4 text-fg">
        <div
          role="alert"
          className="w-full max-w-md rounded-card border border-border bg-surface p-6 text-center space-y-4 shadow-sm"
        >
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-danger-bg text-danger">
            <AlertTriangle className="h-6 w-6" aria-hidden="true" />
          </div>
          <div className="space-y-1.5">
            <h1 className="text-ds-lg font-semibold text-fg">{title}</h1>
            <p className="text-ds-sm text-fg-secondary">{description}</p>
          </div>
          <button
            type="button"
            onClick={this.handleReload}
            className="inline-flex items-center justify-center gap-2 rounded-pill bg-primary px-5 py-2.5 text-ds-sm font-medium text-primary-fg hover:opacity-90 transition-opacity"
          >
            <RefreshCw className="h-4 w-4" aria-hidden="true" />
            {reloadLabel}
          </button>
        </div>
      </div>
    );
  }
}
