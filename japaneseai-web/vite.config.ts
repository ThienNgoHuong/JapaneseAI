import { defineConfig,loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig(({mode})=>{
 const env=loadEnv(mode,process.cwd(),'')
 const base=(env.VITE_API_BASE_URL||'/api').replace(/\/+$/,'')
 const path=base.startsWith('/')&&!base.startsWith('//')?base:'/api'
 return {
  plugins:[react()],
  server:{proxy:{[path]:{
   target:env.DEV_API_PROXY_TARGET||'https://localhost:7161',changeOrigin:true,secure:false,
   rewrite:(url:string)=>'/api'+url.slice(path.length),
  }}},
 }
})
