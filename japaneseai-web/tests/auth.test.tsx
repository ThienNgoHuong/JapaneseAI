import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
vi.unmock('../src/components/AuthContext')
vi.mock('../src/api/authApi',()=>({currentUser:vi.fn(),login:vi.fn(),logout:vi.fn(),authRequest:vi.fn(),resetCsrf:vi.fn(),authProviders:vi.fn(),googleLoginUrl:(returnUrl?:string|null,rememberMe=false)=>'/api/auth/google/start'+(returnUrl||rememberMe?'?'+new URLSearchParams({...(returnUrl?{returnUrl}:{}),...(rememberMe?{rememberMe:'true'}:{})}).toString():'')}))
import { authProviders,currentUser,login,authRequest } from '../src/api/authApi'
import { AuthProvider,RequireAuth,RequireAdmin } from '../src/components/AuthContext'
import AuthPages,{safeReturnUrl} from '../src/pages/AuthPages'
const user={id:'user-a',email:'test@example.test',displayName:'Học viên',roles:['User']}
beforeEach(()=>{vi.mocked(currentUser).mockResolvedValue(null);vi.mocked(authProviders).mockResolvedValue({google:false})})
afterEach(()=>{cleanup();vi.resetAllMocks()})
function mount(path='/login'){
  render(<MemoryRouter initialEntries={[path]}><AuthProvider><Routes><Route path="/login" element={<AuthPages/>}/><Route path="/signup" element={<AuthPages/>}/><Route path="/confirm-email" element={<AuthPages/>}/><Route path="/email-confirmed" element={<AuthPages/>}/><Route element={<RequireAuth/>}><Route path="/readings/42" element={<h1>Bài đọc riêng</h1>}/><Route element={<RequireAdmin/>}><Route path="/admin" element={<h1>Admin content</h1>}/></Route></Route></Routes></AuthProvider></MemoryRouter>)
}
it('redirects guests from protected pages to login',async()=>{mount('/readings/42');expect(await screen.findByRole('heading',{name:'Chào mừng bạn trở lại'})).toBeTruthy();expect(screen.queryByText('Bài đọc riêng')).toBeNull()})
it('logs in and returns to the original protected page',async()=>{
  vi.mocked(login).mockResolvedValue(user);mount('/login?returnUrl=%2Freadings%2F42')
  fireEvent.change(screen.getByLabelText('Email'),{target:{value:user.email}});fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'MyPassword!2026'}})
  fireEvent.click(screen.getByRole('button',{name:'Đăng nhập'}));expect(await screen.findByText('Bài đọc riêng')).toBeTruthy()
  expect(login).toHaveBeenCalledWith(user.email,'MyPassword!2026',false)
})
it('does not allow a User onto an Admin page',async()=>{vi.mocked(currentUser).mockResolvedValue(user);mount('/admin');expect(await screen.findByRole('heading',{name:'Bạn không có quyền truy cập trang này.'})).toBeTruthy();expect(screen.queryByText('Admin content')).toBeNull()})
it('allows an Admin onto the Admin page',async()=>{vi.mocked(currentUser).mockResolvedValue({...user,roles:['Admin']});mount('/admin');expect(await screen.findByText('Admin content')).toBeTruthy()})
it('validates password confirmation before signup',async()=>{
  mount('/signup');fireEvent.change(screen.getByLabelText('Tên hiển thị'),{target:{value:'Học viên'}});fireEvent.change(screen.getByLabelText('Email'),{target:{value:user.email}})
  fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'MyPassword!2026'}});fireEvent.change(screen.getByLabelText('Nhập lại mật khẩu'),{target:{value:'OtherPassword!2026'}})
  fireEvent.click(screen.getByRole('button',{name:'Tạo tài khoản'}));expect(await screen.findByRole('alert')).toBeTruthy();expect(authRequest).not.toHaveBeenCalled()
})
it.each(['https://evil.example','//evil.example','/\\evil.example','/\n/evil.example'] )('rejects an external or malformed return URL %s',value=>{expect(safeReturnUrl(value)).toBe('/dashboard')})
it('automatically confirms without editable email or a confirmation button, then shows success',async()=>{
  vi.mocked(authRequest).mockResolvedValue({message:'Đã xác nhận'});mount('/confirm-email?email=test%40example.test&token=abc')
  expect(screen.queryByLabelText('Email')).toBeNull()
  expect(await screen.findByRole('heading',{name:'Sẵn sàng học cùng OhlaJapa!'})).toBeTruthy()
  expect(authRequest).toHaveBeenCalledTimes(1)
  expect(authRequest).toHaveBeenCalledWith('confirm-email',{email:user.email,token:'abc'});expect(login).not.toHaveBeenCalled()
})
it('does not submit an activation link missing its token',async()=>{
  mount('/confirm-email?email=test%40example.test');expect(await screen.findByRole('alert')).toBeTruthy();expect(authRequest).not.toHaveBeenCalled();expect(screen.queryByLabelText('Email')).toBeNull()
})
it('lets the user retry a failed automatic confirmation',async()=>{
  vi.mocked(authRequest).mockRejectedValueOnce(new Error('Link không hợp lệ')).mockResolvedValueOnce({})
  mount('/confirm-email?email=test%40example.test&token=abc');await screen.findByRole('alert');fireEvent.click(screen.getByRole('button',{name:'Thử lại'}));expect(await screen.findByRole('heading',{name:'Sẵn sàng học cùng OhlaJapa!'})).toBeTruthy();expect(authRequest).toHaveBeenCalledTimes(2)
})

it('does not let a slow initial session check undo a successful login',async()=>{
  let finish!:(value:null)=>void
  vi.mocked(currentUser).mockReturnValue(new Promise(resolve=>{finish=resolve}))
  vi.mocked(login).mockResolvedValue(user);mount('/login?returnUrl=%2Freadings%2F42')
  fireEvent.change(screen.getByLabelText('Email'),{target:{value:user.email}});fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'MyPassword!2026'}})
  fireEvent.click(screen.getByRole('button',{name:'Đăng nhập'}));await screen.findByText('Bài đọc riêng')
  await act(async()=>{finish(null)})
  expect(screen.getByText('Bài đọc riêng')).toBeTruthy()
})

it('switches the signup UI and flag without losing form input', async () => {
  mount('/signup')
  await screen.findByRole('heading',{name:'Bắt đầu học cùng OhlaJapa'})
  fireEvent.change(screen.getByLabelText('Tên hiển thị'),{target:{value:'Học viên riêng'}})
  fireEvent.change(screen.getByLabelText('Email'),{target:{value:'learner@example.test'}})
  fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'Password!2026'}})
  expect(document.querySelector('.language-toggle img')?.getAttribute('src')).toBe('/flags/vn.svg')
  fireEvent.click(screen.getByRole('button',{name:'Ngôn ngữ'}));fireEvent.click(screen.getByRole('option',{name:'English'}))
  expect(screen.getByRole('heading',{name:'Start learning with OhlaJapa'})).toBeTruthy()
  expect((screen.getByLabelText('Display name') as HTMLInputElement).value).toBe('Học viên riêng')
  expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('Password!2026')
  expect(document.querySelector('.language-toggle img')?.getAttribute('src')).toBe('/flags/gb.svg')
  expect(screen.getByRole('banner')).toBeTruthy();expect(screen.getByRole('contentinfo')).toBeTruthy()
  fireEvent.click(screen.getByRole('button',{name:'Language'}));fireEvent.click(screen.getByRole('option',{name:'Tiếng Việt'}))
  expect(screen.getByRole('heading',{name:'Bắt đầu học cùng OhlaJapa'})).toBeTruthy()
  expect((screen.getByLabelText('Email') as HTMLInputElement).value).toBe('learner@example.test')
})

it('identifies a mismatched confirmation next to the field and preserves its value',async()=>{
  mount('/signup');await screen.findByRole('heading',{level:1,name:'Bắt đầu học cùng OhlaJapa'})
  fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'Password!2026'}})
  const confirm=screen.getByLabelText('Nhập lại mật khẩu') as HTMLInputElement
  fireEvent.change(confirm,{target:{value:'OtherPassword!2026'}});fireEvent.blur(confirm)
  expect(confirm.getAttribute('aria-invalid')).toBe('true')
  expect(document.getElementById(confirm.getAttribute('aria-describedby')!)?.textContent).toBe('Hai mật khẩu chưa khớp.')
  expect(confirm.value).toBe('OtherPassword!2026')
})

it('takes a newly signed-in Admin to administration by default',async()=>{
 vi.mocked(login).mockResolvedValue({...user,roles:['User','Admin']});mount('/login');fireEvent.change(screen.getByLabelText('Email'),{target:{value:user.email}});fireEvent.change(screen.getByLabelText('Mật khẩu'),{target:{value:'MyPassword!2026'}});fireEvent.click(screen.getByRole('button',{name:'Đăng nhập'}));expect(await screen.findByText('Admin content')).toBeTruthy()
})

it('shows Google sign-in button only when enabled by server and preserves returnUrl',async()=>{
 vi.mocked(authProviders).mockResolvedValue({google:true})
 mount('/login?returnUrl=%2Freadings%2F42')
 const googleLink=await screen.findByRole('link',{name:'Tiếp tục với Google'})
 expect(googleLink.getAttribute('href')).toBe('/api/auth/google/start?returnUrl=%2Freadings%2F42')
})

it('hides Google sign-in button when disabled and shows localized callback errors',async()=>{
 vi.mocked(authProviders).mockResolvedValue({google:false})
 mount('/login?authError=google_disabled')
 expect(await screen.findByRole('alert')).toBeTruthy()
 expect(screen.getByText('Tài khoản của bạn đang bị khóa hoặc tạm ngừng hoạt động.')).toBeTruthy()
 expect(screen.queryByRole('link',{name:'Tiếp tục với Google'})).toBeNull()
})
