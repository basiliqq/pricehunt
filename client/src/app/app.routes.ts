import { Routes } from '@angular/router';

// Each screen is its own lazy chunk: the history table and its Material modules are not downloaded
// until someone opens the history.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'search' },
  {
    path: 'search',
    title: 'Search · PriceHunt',
    loadComponent: () => import('./features/search/search-page').then((m) => m.SearchPage),
  },
  {
    path: 'history',
    title: 'History · PriceHunt',
    loadComponent: () => import('./features/history/history-page').then((m) => m.HistoryPage),
  },
  { path: '**', redirectTo: 'search' },
];
