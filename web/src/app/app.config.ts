import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { authInterceptor } from './auth/auth.interceptor';
import { IDENTITY_PROVIDER } from './auth/identity-provider';
import { OidcProvider } from './auth/oidc-provider';
import { APP_CONFIG, AppConfig } from './config/app-config';

export const appConfig = (config: AppConfig): ApplicationConfig => ({
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    { provide: APP_CONFIG, useValue: config },
    {
      provide: IDENTITY_PROVIDER,
      useValue: new OidcProvider(config.issuer, location.origin, (url, how) => location[how](url)),
    },
  ],
});
