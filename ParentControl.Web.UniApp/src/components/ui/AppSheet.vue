<script setup lang="ts">
// 从下往上的选择面板。手机上贴着屏幕底部，方便单手操作；电脑上居中显示，宽度有限。
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import { computed, ref } from 'vue'
import { useResponsive } from '@/composables/useResponsive'
import AppIcon from './AppIcon.vue'
import NativeTag from './NativeTag'

defineProps<{
  title?: string
  description?: string
}>()

const { isDesktop } = useResponsive()
const popupRef = ref<InstanceType<typeof UniPopup>>()

const popupType = computed(() => (isDesktop.value ? 'center' : 'bottom'))

function open() {
  popupRef.value?.open()
}

function close() {
  popupRef.value?.close()
}

defineExpose({ open, close })
</script>

<template>
  <UniPopup ref="popupRef" :type="popupType" mask-background-color="rgba(13, 42, 28, 0.5)">
    <view
      class="app-dialog" :class="isDesktop ? 'app-dialog--center' : `
        app-dialog--sheet
      `"
    >
      <view class="app-dialog__head">
        <view class="min-w-0">
          <NativeTag v-if="title" tag="h2" class="t-card app-dialog__title">
            {{ title }}
          </NativeTag>
          <view v-if="description" class="t-small muted mt-0.5">
            {{ description }}
          </view>
        </view>
        <NativeTag tag="button" type="button" class="icon-btn -mr-2 -mt-1" aria-label="关闭" @click="close">
          <AppIcon name="x" :size="20" />
        </NativeTag>
      </view>

      <view class="app-dialog__body">
        <slot />
      </view>

      <view v-if="$slots.footer" class="app-dialog__foot">
        <slot name="footer" />
      </view>
    </view>
  </UniPopup>
</template>
