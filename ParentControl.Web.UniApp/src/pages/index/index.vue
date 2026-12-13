<script setup lang="ts">
import type { ConsoleTab } from '@/components/layout/consoleTabs'
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import ConfigForm from '@/components/config/ConfigForm.vue'
import AppUsageList from '@/components/device/AppUsageList.vue'
import AppHeader from '@/components/layout/AppHeader.vue'
import AppTabBar from '@/components/layout/AppTabBar.vue'
import { consoleTabs } from '@/components/layout/consoleTabs'
import DeviceSwitcher from '@/components/layout/DeviceSwitcher.vue'
import ScenarioManager from '@/components/scenario/ScenarioManager.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import OverviewPane from '@/components/views/OverviewPane.vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useResponsive } from '@/composables/useResponsive'
import { authState, checkSession, goToLoginPage, logout } from '@/services/api'
import { useWebSocket } from '@/services/websocket'
import { useAppStore } from '@/stores/app'
import { playEntrance } from '@/utils/kitMotion'

const appStore = useAppStore()
const ws = useWebSocket()
const deviceStatusRefresh = useDeviceStatusRefresh()
const { keyboardOpen } = useResponsive()

// 当前页面：电脑上由顶栏中间的链接切换，手机上由底部标签栏切换
const activeTab = ref<ConsoleTab>('overview')

const hasOnlineDevices = computed(() => appStore.onlineDevices.length > 0)

// 当前页面的名字（页面区域的读屏标签）
const activeTabLabel = computed(() => consoleTabs.find(item => item.id === activeTab.value)?.label || '控制台')

// 选中的电脑不在线时它不在在线列表里，此时为空
const selectedDevice = computed(() =>
  appStore.onlineDevices.find(d => d.deviceId === appStore.selectedDeviceId) || null)

let messageListenersReady = false
let consoleRunning = false

// 登录后才连接服务端、拉取设备。第一次拿到电脑列表、页面画出来之后，让标题入场一次。
async function startConsole() {
  if (consoleRunning) {
    return
  }
  consoleRunning = true

  ws.connect()

  if (!messageListenersReady) {
    messageListenersReady = true
    appStore.initializeMessageListeners()
  }

  const firstRefresh = deviceStatusRefresh.refreshAllDevices()
  deviceStatusRefresh.startAutoRefresh('', 5)

  await firstRefresh
  await nextTick()
  playEntrance()
}

// 退出登录或登录失效后停止一切后台活动
function stopConsole() {
  if (!consoleRunning) {
    return
  }
  consoleRunning = false
  deviceStatusRefresh.cleanup()
  ws.pause()
  appStore.updateOnlineDevices([])
}

// 退出登录后 authState 变为 loggedOut，下面监听到后转到登录页
async function handleLogout() {
  await logout()
  authState.value = 'loggedOut'
}

function switchTab(tab: ConsoleTab) {
  if (tab === activeTab.value) {
    return
  }
  activeTab.value = tab
  // 换页面后从顶部开始看
  uni.pageScrollTo({ scrollTop: 0, duration: 0 })
}

// 浏览器标签页的标题跟着当前页面变
watch(activeTab, (tab) => {
  const item = consoleTabs.find(candidate => candidate.id === tab)
  uni.setNavigationBarTitle({ title: item ? `${item.label} · 家长控制` : '家长控制' })
}, { immediate: true })

// 地址里带 tab=usage、tab=scenarios 或 tab=settings 时直接打开那个页面（例如从别处链接过来）
onLoad((query) => {
  const tab = String(query?.tab ?? '')
  if (consoleTabs.some(item => item.id === tab)) {
    activeTab.value = tab as ConsoleTab
  }
})

onMounted(async () => {
  console.log('ParentControl H5 页面加载')

  // 加载保存的配置
  appStore.loadConfig()

  await checkSession()
  if (authState.value === 'loggedIn') {
    startConsole()
  }
  else {
    goToLoginPage()
  }
})

// 登录成功后进入控制台；登录失效时停掉后台活动并回到登录页。
// handleLogout 里 authState 可能已经是 loggedOut（注销请求返回 401 时），那时已经转过去了，这里不会再触发。
watch(authState, (state) => {
  if (state === 'loggedIn') {
    startConsole()
    return
  }
  stopConsole()
  if (state !== 'checking') {
    goToLoginPage()
  }
})

onUnmounted(() => {
  // 保持 WebSocket 连接，不断开
  deviceStatusRefresh.cleanup()
})
</script>

<template>
  <view>
    <!-- 确认登录状态的一小会儿：转去登录页之前先显示一句话，不留一片空白 -->
    <view
      v-if="authState !== 'loggedIn'"
      class="
        flex min-h-screen flex-col items-center justify-center gap-3 px-6
        text-center
      "
    >
      <AppIcon name="monitor" :size="40" class="text-gray-300" />
      <text class="t-body muted">正在打开家长控制…</text>
    </view>

    <template v-else>
      <AppHeader :active="activeTab" @change="switchTab" @logout="handleLogout" />

      <NativeTag id="top" tag="main" tabindex="-1" class="console-main ui">
        <NativeTag tag="section" class="console-page hero" data-enter :aria-label="activeTabLabel">
          <!-- 内容都在同一个宽度的容器里（工具包的 .wrap）：左右两边的留白相等，所有内容对齐到同一对边线 -->
          <view class="wrap">
            <!-- 切换要管理的电脑 -->
            <DeviceSwitcher />

            <!-- 没有在线的电脑 -->
            <NativeTag
              v-if="!hasOnlineDevices" tag="header" class="
                page-head console-page__body
              "
            >
              <view class="min-w-0">
                <view class="t-label muted">
                  概览
                </view>
                <NativeTag tag="h1" class="t-h2 page-head__title">
                  还没有在线的电脑
                </NativeTag>
                <NativeTag tag="p" class="t-lead muted page-head__lead">
                  请确认孩子电脑上的家长控制客户端已经启动，并且能连上服务端。
                </NativeTag>
              </view>
            </NativeTag>

            <!-- 选中的电脑不在线 -->
            <NativeTag
              v-else-if="!selectedDevice" tag="header" class="
                page-head console-page__body
              "
            >
              <view class="min-w-0">
                <view class="t-label muted">
                  概览
                </view>
                <NativeTag tag="h1" class="t-h2 page-head__title">
                  {{ appStore.selectedDeviceId || '这台电脑' }} 现在不在线
                </NativeTag>
                <NativeTag tag="p" class="t-lead muted page-head__lead">
                  可能已经关机或者断网。想管理别的电脑，点上面它的名字切换过去。
                </NativeTag>
              </view>
            </NativeTag>

            <!-- 已选择在线的电脑：显示各个页面 -->
            <view v-else class="console-page__body">
              <OverviewPane v-show="activeTab === 'overview'" @navigate="switchTab" />
              <AppUsageList v-show="activeTab === 'usage'" />
              <ScenarioManager v-show="activeTab === 'scenarios'" />
              <ConfigForm v-show="activeTab === 'settings'" />
            </view>
          </view>
        </NativeTag>
      </NativeTag>

      <AppTabBar :active="activeTab" :hidden="keyboardOpen" @change="switchTab" />

      <NativeTag tag="footer" class="console-footer">
        <view class="wrap">
          <text class="t-small muted">程序名称和图标归各自的所有者所有。</text>
        </view>
      </NativeTag>
    </template>
  </view>
</template>

<style lang="scss">
page {
  background-color: var(--bg);
}
</style>
