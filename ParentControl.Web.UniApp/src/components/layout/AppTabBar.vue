<script setup lang="ts">
import type { ConsoleTab } from './consoleTabs'
// 手机和平板上的底部标签栏（nav.actionbar）：大拇指够得着的地方切换页面。电脑端不显示，页面的切换在顶栏。
// actionbar 是工具包自己的类名（它给宣传页准备的“贴底操作栏”，640 像素以下有它的样式）：
// 工具包默认把它藏在屏幕外、等它的脚本决定什么时候出来；这里带上 data-bar="always"，让它一直在。
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import { consoleTabs } from './consoleTabs'

defineProps<{
  active: ConsoleTab
  // 手机弹出软键盘时隐藏，免得挡住输入框
  hidden?: boolean
}>()

const emit = defineEmits<{
  (e: 'change', tab: ConsoleTab): void
}>()
</script>

<template>
  <NativeTag
    tag="nav"
    class="actionbar"
    data-bar="always"
    :class="hidden ? 'actionbar--hidden' : ''"
    aria-label="控制台的页面"
  >
    <view class="actionbar__row">
      <NativeTag
        v-for="item in consoleTabs"
        :key="item.id"
        tag="button"
        type="button"
        class="actionbar__tab"
        :aria-current="active === item.id ? 'page' : undefined"
        @click="emit('change', item.id)"
      >
        <AppIcon :name="item.icon" :size="22" />
        <text>{{ item.label }}</text>
      </NativeTag>
    </view>
  </NativeTag>
</template>
