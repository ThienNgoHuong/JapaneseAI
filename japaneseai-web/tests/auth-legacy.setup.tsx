import { beforeEach } from 'vitest'
import { setLanguage } from '../src/i18n/language'
beforeEach(() => { setLanguage('vi'); localStorage.clear() })
// Existing feature tests exercise authenticated screens; auth behavior has its
// own tests using the real provider and guards.
import { vi } from 'vitest'
vi.mock('../src/components/AuthContext',async()=>{
  const {Outlet}=await import('react-router-dom')
  return {AuthProvider:({children}:{children:import('react').ReactNode})=>children,RequireAuth:()=> <Outlet/>,RequireAdmin:()=> <Outlet/>,useAuth:()=>({user:{id:'legacy-feature-test-user',email:'test@example.test',displayName:'Minh Anh',roles:['User','Admin']},loading:false,error:'',setUser:vi.fn(),retry:vi.fn(),signOut:vi.fn()})}
})
vi.mock('../src/api/authApi',async original=>({...await original<typeof import('../src/api/authApi')>(),secureFetch:(url:string,options?:RequestInit)=>fetch(url,options)}))
