import type { UserInfo } from '@vben/types';

import { requestClient } from '#/api/request';
import { resolveFileUrlApi } from '#/api/system/file';

export interface BackendUserInfo {
  id: number;
  name: string;
  email: string;
  avatar?: string | null;
  departmentId?: number | null;
  roles: string[];
  permissions: string[];
}

/**
 * 把静态上传路径换取为带签名的临时访问 URL（<img> 无法携带 Authorization 头）
 */
async function resolveUploadUrl(path?: string | null) {
  if (!path || !path.startsWith('uploads/')) {
    return path || '';
  }

  try {
    const res = await resolveFileUrlApi(path);
    return res?.fileUrl || path;
  } catch {
    return path;
  }
}

/**
 * 获取用户信息
 */
export async function getUserInfoApi() {
  const backendUserInfo =
    await requestClient.get<BackendUserInfo>('/auth/user-info');
  // 将后端用户信息转换为前端UserInfo格式
  const avatar = await resolveUploadUrl(backendUserInfo.avatar);
  const userInfo: UserInfo = {
    userId: String(backendUserInfo.id),
    username: backendUserInfo.email,
    realName: backendUserInfo.name,
    avatar,
    roles: backendUserInfo.roles,
    desc: '',
    homePath: '/dashboard',
    token: '',
  };
  return {
    userInfo,
    permissions: backendUserInfo.permissions,
  };
}
