import { InjectionToken } from '@angular/core';

export interface AppConfig {
  apiUrl: string;
  /** The address of the identity provider, as its tokens write it. */
  issuer: string;
}

export async function loadConfig(fetchFn: typeof fetch, timeoutMs: number): Promise<AppConfig> {
  const response = await fetchFn('/config.json', { signal: AbortSignal.timeout(timeoutMs) });
  if (response.status !== 200) {
    throw new Error(`config.json answered ${response.status}`);
  }
  const config = (await response.json()) as AppConfig;
  return { apiUrl: address(config, 'apiUrl'), issuer: address(config, 'issuer') };
}

function address(config: AppConfig, name: keyof AppConfig): string {
  if (!/^https?:\/\/./.test(config[name])) {
    throw new Error(`config.json has no usable ${name}`);
  }
  return config[name].replace(/\/+$/, '');
}

export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG');
