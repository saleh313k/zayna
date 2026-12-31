// Catches render errors and failed lazy-loaded chunks (e.g. after a new release) instead of a blank page.
import React from 'react';
import { withTranslation } from 'react-i18next';

class ErrorBoundary extends React.Component {
  constructor(props) {
    super(props);
    this.state = { failed: false };
  }

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidUpdate(previous) {
    // Navigating elsewhere clears the error.
    if (this.state.failed && previous.resetKey !== this.props.resetKey) this.setState({ failed: false });
  }

  render() {
    const { t, children } = this.props;
    if (!this.state.failed) return children;
    return (
      <div role="alert" className="min-h-[60vh] flex flex-col items-center justify-center gap-4 p-6 text-center">
        <h1 className="text-2xl text-primary">{t('crash.title')}</h1>
        <p className="text-gray-600">{t('crash.body')}</p>
        <button type="button" className="btn-primary" onClick={() => window.location.reload()}>{t('crash.reload')}</button>
      </div>
    );
  }
}

export default withTranslation()(ErrorBoundary);
