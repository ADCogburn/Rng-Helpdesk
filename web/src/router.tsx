import { createBrowserRouter, type RouteObject } from 'react-router'
import { RequireAdmin, RequireAuth, RequireOwner } from '@/auth/guards'
import { RouteError } from '@/components/layout/RouteError'
import { RouteFallback } from '@/components/layout/RouteFallback'

/** Every route is lazy; page files export `Component`. Exported separately so tests can use a memory router. */
export const routes: RouteObject[] = [
  {
    lazy: () => import('./pages/RootLayout'),
    HydrateFallback: RouteFallback,
    // Static, not lazy: it must render even when a lazy route's chunk can't be fetched.
    ErrorBoundary: RouteError,
    children: [
      {
        // AuthProvider needs router hooks, so it is a layout route rather than wrapping the router.
        lazy: () => import('./auth/AuthLayout'),
        children: [
          { index: true, lazy: () => import('./pages/LandingPage') },
          { path: 'login', lazy: () => import('./pages/LoginPage') },
          {
            element: <RequireAuth allowPasswordChange />,
            children: [
              {
                path: 'account/change-password',
                lazy: () => import('./pages/ChangePasswordPage'),
              },
            ],
          },
          {
            element: <RequireAuth />,
            children: [
              { path: 'me', lazy: () => import('./pages/MePage') },
              { path: 'events', lazy: () => import('./pages/EventsPage') },
              { path: 'events/:id', lazy: () => import('./pages/EventDetailPage') },
              {
                element: <RequireOwner />,
                children: [
                  { path: 'guides', lazy: () => import('./pages/GuidesPage') },
                  { path: 'guides/:id', lazy: () => import('./pages/GuidePage') },
                ],
              },
              {
                element: <RequireAdmin />,
                children: [
                  {
                    path: 'admin',
                    lazy: () => import('./pages/admin/AdminLayout'),
                    children: [
                      { index: true, lazy: () => import('./pages/admin/AdminDashboardPage') },
                      { path: 'members', lazy: () => import('./pages/admin/MembersPage') },
                      { path: 'members/new', lazy: () => import('./pages/admin/NewMemberPage') },
                      { path: 'members/:id', lazy: () => import('./pages/admin/MemberDetailPage') },
                      { path: 'rank-sync', lazy: () => import('./pages/admin/RankSyncPage') },
                      { path: 'ranks', lazy: () => import('./pages/admin/RankThresholdsPage') },
                      { path: 'events', lazy: () => import('./pages/admin/EventsPage') },
                      { path: 'events/new', lazy: () => import('./pages/admin/EventEditorPage') },
                      { path: 'events/:id', lazy: () => import('./pages/admin/EventEditorPage') },
                      {
                        path: 'recent-changes',
                        lazy: () => import('./pages/admin/RecentChangesPage'),
                      },
                      {
                        path: 'activity-points',
                        lazy: () => import('./pages/admin/ActivityPointsPage'),
                      },
                      { path: 'newsletter', lazy: () => import('./pages/admin/NewsletterPage') },
                      { path: 'dink', lazy: () => import('./pages/admin/DinkAdminPage') },
                    ],
                  },
                ],
              },
            ],
          },
          { path: '*', lazy: () => import('./pages/NotFoundPage') },
        ],
      },
    ],
  },
]
export const createRouter = () => createBrowserRouter(routes)
