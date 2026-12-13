// 渲染一个真实的 HTML 元素（h1、header、main、section、nav、footer、button 这些）。
// uni-app 的 <view>、<text> 在网页上会变成自定义标签（uni-view、uni-text），
// 屏幕阅读器和设计检查工具认不出哪个是标题、哪个是导航，所以有语义的标签用这个组件来渲染。
// 只用于网页端（H5）。
import { defineComponent, h } from 'vue'

// 这个项目的基础重置是按 uni-app 改写的，只管 uni-button、uni-input 这些自定义标签，
// 不管真实的 button、input。所以给真实的表单元素带上这几个类，重置样式写在 styles/base.scss 里。
const CONTROL_CLASS: Record<string, string> = {
  button: 'native-control native-button',
  input: 'native-control native-input',
  select: 'native-control native-select',
  textarea: 'native-control native-textarea',
}

export default defineComponent({
  name: 'NativeTag',
  inheritAttrs: false,
  props: {
    tag: {
      type: String,
      default: 'div',
    },
  },
  setup(props, { slots, attrs }) {
    // class、type、aria-* 和事件监听都原样传给元素
    return () => h(props.tag, { ...attrs, class: [attrs.class, CONTROL_CLASS[props.tag]] }, slots.default ? slots.default() : [])
  },
})
