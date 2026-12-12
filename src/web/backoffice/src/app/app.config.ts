import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, EnvironmentProviders, Provider, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { MatIconRegistry } from '@angular/material/icon';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { loadingInterceptor } from './loading/loading.interceptor';
import { apiInterceptor } from './session/api.interceptor';
import { SessionService } from './session/session.service';

export const materialDefaults: (Provider | EnvironmentProviders)[] = [
  provideAppInitializer(() => {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
  }),
];

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    materialDefaults,
    provideRouter(routes),
    provideHttpClient(withInterceptors([loadingInterceptor, apiInterceptor])),
    provideAppInitializer(() => {
      void inject(SessionService).load();
    }),
  ],
};
