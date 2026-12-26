/* glibc 2.29 이 새 판을 붙인 수학 함수를 옛 판으로: 2.28(Rocky 8 · Debian 10)에서도 켜지게. 모든 .so 에 넣고 밖에는 보이지 않는다 */
#ifdef __aarch64__
#define V "GLIBC_2.17"
#else
#define V "GLIBC_2.2.5"
#endif
#define F1(n) double old_##n(double); __asm__(".symver old_" #n "," #n "@" V); __attribute__((visibility("hidden"))) double n(double x) { return old_##n(x); }
F1(exp) F1(log) F1(exp2) F1(log2)
double old_pow(double, double); __asm__(".symver old_pow,pow@" V); __attribute__((visibility("hidden"))) double pow(double x, double y) { return old_pow(x, y); }
