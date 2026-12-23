import { Component, type ReactNode } from 'react'
import { PageHeading } from '../shared/PageHeading'

// shows a message when something inside of it can't be rendered, react would otherwise remove the whole page (only classes can do this)
// failed requests and errors in event handlers don't get here, so components still have to handle those
export class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  render() {
    if (!this.state.failed) return this.props.children
    return (
      <section role="alert">
        <PageHeading>Something went wrong</PageHeading>
        <p>This page could not be shown.</p>
        <a className="button primary" href="/">Start again</a>
      </section>
    )
  }
}
