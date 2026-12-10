"""voicelab-server：照 api-contract.md（v0.1）提供語音合成 API 的薄包裝。

後端是外掛式的（voicelab_server.backends.*）：第一個大模型後端是 Qwen3-TTS（設計聲音＋照參考音念）。
"""

__version__ = "0.1.0"
API_VERSION = "0.1"
