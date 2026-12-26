// Build using the Windhawk compiler in -DWH_EDITING mode. Fake content only, no worker or hooks.
#include "game-notices-cn.wh.cpp"
#include <cstdio>
#include <cstdlib>
int passed=0,failed=0;
#define CHECK(x) do {if(!(x)) {printf("FAIL: line %d: %s\n",__LINE__,#x);failed++;}else passed++;}while(0)
int main(){
    setvbuf(stdout,nullptr,_IONBF,0);
    CHECK(ParseCode(L"测试登录",L"【示例】您的验证码为：１２３４５６，请勿泄露。").value==L"123456");
    CHECK(ParseCode(L"用户 8312",L"登录验证码：045690，5分钟内有效").value==L"045690");
    CHECK(ParseCode(L"验证码",L"0138").value==L"0138");
    CHECK(ParseCode(L"验证码 631512",L"12 分钟有效").value==L"631512");
    CHECK(ParseCode(L"新邮件",L"720 564 是你的登录验证码。").value==L"720564");
    CHECK(ParseCode(L"新邮件",L"登录动态密码为 793-063，五分钟内有效。").value==L"793063");
    CHECK(ParseCode(L"安全中心",L"本次驗證碼為：908267").value==L"908267");
    CHECK(ParseCode(L"QQ",L"您的校验码是【032911】").value==L"032911");
    CHECK(ParseCode(L"Microsoft",L"Your verification code is 938462.").value==L"938462");
    CHECK(ParseCode(L"Telegram",L"Login code: 84753").value==L"84753");
    CHECK(ParseCode(L"Code",L"896521 is your security code.").value==L"896521");
    CHECK(ParseCode(L"邮件",L"一次性口令：12345678").value==L"12345678");
    CHECK(ParseCode(L"",L"登录验证码为： 005420，请勿泄露给他人，尾号 0012").value==L"005420");
    CHECK(ParseCode(L"帐号安全中心",L"安全码：4827").value==L"4827");
    CHECK(ParseCode(L"邮箱",L"验证码：129836，客服电话 4001234567").value==L"129836");
    CHECK(ParseCode(L"公告",L"周四 2026-12-25 寄出，编号 204891").value.empty());
    CHECK(ParseCode(L"新消息",L"订单号 135791，金额 3300 元，尾号 7788").value.empty());
    CHECK(ParseCode(L"验证码",L"请联系 13800138000 获取帮助").value.empty());
    CHECK(ParseCode(L"短信",L"验证码已过期，请拨 12345 重新发送").value.empty());
    CHECK(ParseCode(L"验证",L"验证码 2026-12-27").value.empty());
    CHECK(ParseCode(L"验证码",L"5983.25 元").value.empty());
    CHECK(ParseCode(L"验证码",L"9999元").value.empty());
    CHECK(ParseCode(L"",L"验证码: 888888888888").value.empty());
    CHECK(ParseCode(L"邮件",L"不要向任何人透露验证码。订单号 331547。").value.empty());
    CHECK(ParseCode(L"设备",L"验证码 812451；验证码 722111").value.empty());
    CHECK(ParseCode(L"更新",L"error code: 5029").value.empty());
    CHECK(ParseCode(L"Type",L"验证码：123456，5分钟有效。订单号：439564").value==L"123456");
    CHECK(ParseCode(L"验证",L"１２３４ 是您的验证码，１０分钟有效。").value==L"1234");
    CHECK(ParseCode(L"订单 925781",L"动态口令为：３８００６５，10 分钟内有效。").value==L"380065");
    CHECK(ParseCode(L"通知",L"你的验证码是 AB56C7。").sensitive);
    CHECK(InGameList(L" test.exe | Demo.exe ",L"demo.exe"));
    CHECK(!InGameList(L"outlast.exe|demo1.exe",L"demo.exe"));
    CHECK(OneLine(L"\t 甲\r\n\n乙 \t")==L"甲 乙");
    ToastInfo t;t.id=L"1";t.app=L"Outlook";t.title=L"示例 · 登录验证";t.text=L"本次登录验证码为 045690，5 分钟内有效。";
    auto match=ParseCode(t.title,t.text);
    OverlayOptions opts;
    auto mk=MakeTop(t,match,opts,100000,true);
    CHECK(mk.headline==L"收到验证码" && mk.detail.empty() && mk.count==1);
    opts.privacy=L"skip";
    CHECK(!MakeTop(t,match,opts,0,true).count);
    opts.privacy=L"show";
    CHECK(MakeTop(t,match,opts,0,true).detail==t.text);
    opts.sourceOnly=true;
    CHECK(MakeTop(t,match,opts,0,true).detail.empty());
    CHECK(OneLine(L"a\nb")==L"a b");
    opts.sourceOnly=false;opts.privacy=L"digits";
    CHECK(MakeTop(t,match,opts,0,true).headline==L"验证码  045690");
    CHECK(MakeTop(t,match,opts,0,true).detail.empty());
    CHECK(MakeTop(t,CodeMatch{true,L""},opts,0,true).headline==L"收到验证码");
    CHECK(MakeTop(t,match,opts,0,false).headline==L"Code  045690");
    opts.privacy=L"mask";
    CHECK(MakeTop(t,match,opts,0,false).headline==L"Verification code received");
    opts.sourceOnly=true;
    CHECK(MakeTop(t,match,opts,0,false).headline==L"New notification");
    CHECK(MakeTop(ToastInfo{},match,opts,0,false).source==L"Notification");
    printf("%d passed; %d failed\n",passed,failed);
    return failed>0;
}
