using Microsoft.AspNetCore.Mvc;
using SCS_Portal.Constants;
using SCS_Portal.Data;

namespace SCS_Portal.Controllers
{
    public class PersonnelController : BaseController
    {

        private readonly ApplicationDBContext _tigercontext;
        private readonly IConfiguration _config;
        private readonly S1DigitalizeDBContext _pgcontext;

        public PersonnelController(ApplicationDBContext contextemp, IConfiguration config, S1DigitalizeDBContext pgcontext) : base(config, contextemp, pgcontext)
        {
            _tigercontext = contextemp;
            _config = config;
            _pgcontext = pgcontext;

        }

        //Page Signature view
        public IActionResult SignatureCapture()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");

            var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);
            var employee = _tigercontext.PNT_Person.FirstOrDefault(e => e.PersonCode == employee_id);

            if (employee == null)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewBag.EmployeeID = employee.PersonCode;
            ViewBag.HasSignature = (employee.PersonPic == null) ? false : true;


            return View();
        }

        public IActionResult MyProfile()
        {
            if (SetLoginNameInViewData()) return RedirectToAction("Login", "Home");
            var employee_id = HttpContext.Session.GetString(SessionKeys.EmployeeId);

            var per_emp = (from person in _tigercontext.PNT_Person
                           join initial in _tigercontext.PNM_Initial
                               on person.InitialID equals initial.InitialID
                           join personDetail in _tigercontext.PNT_PersonDetail
                               on person.PersonID equals personDetail.PersonID
                           where person.PersonCode == employee_id
                           select new
                           {
                               PersonCode = person.PersonCode,
                               PersonName = initial.InitialE + " " + person.FnameE + " " + person.LnameE,
                           }).FirstOrDefault();

            if (per_emp == null)
            {
                return RedirectToAction("Login", "Home");
            }

            ViewData["employee_id"] = per_emp.PersonCode;

            return View(per_emp);
        }

        public IActionResult Index()
        {
            return View();
        }
    }
}
