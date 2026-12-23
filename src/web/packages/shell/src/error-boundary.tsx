import { Component, type ErrorInfo, type ReactNode } from 'react';
import { ProblemView } from './problem-view.js';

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
