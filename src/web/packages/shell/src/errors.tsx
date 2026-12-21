import { isApiProblem } from '@moderato-dev/api';
import { useMessageKeyFormatter } from '@moderato-dev/i18n';
import { Alert, Button, Text } from '@moderato-dev/ui-contracts';
import { Component, type ErrorInfo, type ReactNode } from 'react';
import { useShell } from './context.js';
import { describeError } from './messages.js';

/** Shows an error as an alert with the backend's trace id and, when it can help, a retry. */
export function ProblemView({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { messages } = useShell();
  const formatKey = useMessageKeyFormatter();
  const traceId = isApiProblem(error) ? error.traceId : undefined;
  const canRetry =
    onRetry && (!isApiProblem(error) || error.kind === 'network' || error.kind === 'server');
  return (
    <Alert
      tone="danger"
      title={messages.error.title}
      actions={canRetry ? <Button onPress={onRetry}>{messages.error.retry}</Button> : undefined}
    >
      <Text>{describeError(error, messages, formatKey)}</Text>
      {traceId ? (
        <Text size="sm" tone="muted">
          {messages.error.reference(traceId)}
        </Text>
      ) : null}
    </Alert>
  );
}

interface BoundaryProps {
  children: ReactNode;
  /** Defaults to `ProblemView` with a retry that resets the boundary. */
  fallback?: (error: unknown, reset: () => void) => ReactNode;
  onError?: (error: unknown, info: ErrorInfo) => void;
}

/** Catches render errors below it; the global one wraps the app, routes get their own via the router. */
export class ErrorBoundary extends Component<BoundaryProps, { error: unknown; hasError: boolean }> {
  override state = { error: undefined as unknown, hasError: false };

  static getDerivedStateFromError(error: unknown) {
    return { error, hasError: true };
  }

  override componentDidCatch(error: unknown, info: ErrorInfo): void {
    this.props.onError?.(error, info);
  }

  reset = () => {
    this.setState({ error: undefined, hasError: false });
  };

  override render() {
    if (!this.state.hasError) {
      return this.props.children;
    }
    return this.props.fallback ? (
      this.props.fallback(this.state.error, this.reset)
    ) : (
      <ProblemView error={this.state.error} onRetry={this.reset} />
    );
  }
}
