// signing in returns to the current page; without the parameter that the bff adds after a failed attempt, otherwise the message would be shown again
export function loginUrl({ pathname, search }: { pathname: string; search: string }): string {
  const parameters = new URLSearchParams(search)
  parameters.delete('signin')
  const query = parameters.toString()
  const page = query ? `${pathname}?${query}` : pathname
  return page === '/' ? '/bff/login' : `/bff/login?returnUrl=${encodeURIComponent(page)}`
}
