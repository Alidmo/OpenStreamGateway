import { createRouter, createWebHistory } from 'vue-router'
import DebuggerView from '../views/DebuggerView.vue'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: 'debugger',
      component: DebuggerView,
    },
  ],
})

export default router
