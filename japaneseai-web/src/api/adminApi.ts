import { learningRequest } from './learningApi'
export interface AdminUser {id:string;email:string;displayName:string;emailConfirmed:boolean;isDisabled:boolean;createdAt:string;lockoutEnd:string|null;version:string;roles:string[]}
export interface AdminUserPage {items:AdminUser[];total:number;page:number;pageSize:number}
export interface AdminOverview {totalUsers:number;disabledUsers:number;confirmedUsers:number;admins:number}
export const renameUser=(id:string,displayName:string,version:string)=>learningRequest<AdminUser>('admin/users/'+id,'PATCH',{displayName,version})
export const setUserStatus=(user:AdminUser)=>learningRequest<AdminUser>('admin/users/'+user.id+'/status','PUT',{isDisabled:!user.isDisabled,version:user.version})
