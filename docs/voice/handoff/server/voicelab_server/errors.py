"""OpenAI 格式的錯誤：{"error": {"message", "type", "param", "code"}}。"""
from __future__ import annotations

from typing import Optional

STATUS_TYPE = {
    400: "invalid_request_error",
    401: "authentication_error",
    404: "not_found_error",
    409: "conflict_error",
    413: "invalid_request_error",
    415: "invalid_request_error",
    429: "rate_limit_error",
    500: "server_error",
    503: "unavailable_error",
    504: "timeout_error",
}


class ApiError(Exception):
    def __init__(self, status: int, message: str, code: str = "", param: Optional[str] = None,
                 retry_after: Optional[int] = None):
        super().__init__(message)
        self.status = status
        self.message = message
        self.code = code or STATUS_TYPE.get(status, "error")
        self.param = param
        self.retry_after = retry_after

    def body(self) -> dict:
        return {"error": {"message": self.message, "type": STATUS_TYPE.get(self.status, "server_error"),
                          "param": self.param, "code": self.code}}

    def headers(self) -> dict:
        return {"Retry-After": str(self.retry_after)} if self.retry_after else {}


def bad_request(message: str, param: Optional[str] = None, code: str = "invalid_parameter") -> ApiError:
    return ApiError(400, message, code=code, param=param)


def not_found(message: str, param: Optional[str] = None, code: str = "not_found") -> ApiError:
    return ApiError(404, message, code=code, param=param)
