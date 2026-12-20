#include "stdafx.h"
#include "SecurityAttribute.h"
#include <Sddl.h>


namespace weasel {
void SecurityAttribute::_Init() {
  // Grant local owner and SYSTEM access. Allow low-integrity clients of this user.
  if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(
          L"D:P(A;;GA;;;SY)(A;;GA;;;OW)S:(ML;;NW;;;LW)", SDDL_REVISION_1, &pd, nullptr))
    pd = nullptr;
  sa = {sizeof(SECURITY_ATTRIBUTES),pd,FALSE};
}

SECURITY_ATTRIBUTES* SecurityAttribute::get_attr() {
  return &sa;
}
};  // namespace weasel
