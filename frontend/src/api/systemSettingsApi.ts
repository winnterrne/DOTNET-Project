import { request } from './apiClient';

export interface BackendSystemSetting {
  id: string;
  branchId?: string | null;
  branchName?: string | null;
  settingKey: string;
  settingValue: string;
  dataType: string;
  description?: string | null;
  updatedAt: string;
}

export interface UpdateSystemSettingItem {
  settingKey: string;
  settingValue: string;
  branchId?: string | null;
}

export const systemSettingsApi = {
  getSettings: (branchId?: string) =>
    request<BackendSystemSetting[]>(`/system-settings${branchId ? `?branchId=${branchId}` : ''}`),

  updateSettings: (settings: UpdateSystemSettingItem[]) =>
    request<BackendSystemSetting[]>('/system-settings', {
      method: 'PUT',
      body: JSON.stringify({ settings }),
    }),
};
