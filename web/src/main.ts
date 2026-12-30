import { bootstrapApplication } from '@angular/platform-browser';

import { App } from './app/app';
import { appConfig } from './app/app.config';
import { loadConfig } from './app/config/app-config';
import { showStartFailure } from './app/config/start-failure';

loadConfig(fetch.bind(window), 10_000)
  .then((config) => bootstrapApplication(App, appConfig(config)))
  .catch((error) => showStartFailure(document, error));
