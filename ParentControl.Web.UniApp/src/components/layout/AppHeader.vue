<script setup lang="ts">
import type { ConsoleTab } from './consoleTabs'
// 顶栏：和登录页的顶栏是同一个样子（工具包的 header.nav），标志从左边线开始。
// 电脑端（1024 像素及以上）页面的切换放在顶栏中间；手机上顶栏只放名称、连接状态和退出登录，
// 页面的切换在底部标签栏。
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import ConnectionPill from './ConnectionPill.vue'
import { consoleTabs } from './consoleTabs'

defineProps<{
  active: ConsoleTab
}>()

const emit = defineEmits<{
  (e: 'change', tab: ConsoleTab): void
  (e: 'logout'): void
}>()

// 键盘用户按 Tab 的第一站：跳过顶栏，直接到正文。
// 用按钮而不是 <a href="#top">：这个应用的地址里 # 后面是页面路由，改成 #top 会被当成一个不存在的页面。
function skipToContent() {
  const main = document.getElementById('top')
  if (main) {
    main.focus()
    main.scrollIntoView({ block: 'start' })
  }
}
</script>

<template>
  <NativeTag tag="header" class="nav">
    <NativeTag tag="button" type="button" class="skip-link" @click="skipToContent">
      跳到主要内容
    </NativeTag>
    <view class="wrap nav__bar">
      <NativeTag tag="button" type="button" class="nav__logo" aria-label="家长控制，回到概览" @click="emit('change', 'overview')">
        <view class="mark" data-mark="stack" aria-hidden="true" />
        <text>家长控制</text>
      </NativeTag>

      <!-- 电脑端：页面的切换 -->
      <NativeTag tag="nav" class="nav__links" aria-label="控制台的页面">
        <view v-for="item in consoleTabs" :key="item.id" class="nav__item">
          <NativeTag
            tag="button"
            type="button"
            class="nav__link"
            :aria-current="active === item.id ? 'page' : undefined"
            @click="emit('change', item.id)"
          >
            <text>{{ item.label }}</text>
          </NativeTag>
        </view>
      </NativeTag>

      <view class="console-nav__tools">
        <ConnectionPill />
        <NativeTag
          tag="button"
          type="button"
          class="nav__link console-nav__logout"
          @click="emit('logout')"
        >
          <AppIcon name="log-out" :size="16" />
          <text>退出登录</text>
        </NativeTag>
      </view>
    </view>
  </NativeTag>
</template>
